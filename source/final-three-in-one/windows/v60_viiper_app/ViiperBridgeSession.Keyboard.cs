using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Y700Switch2V60Viiper;

public sealed partial class ViiperBridgeSession
{
    private uint keyboardBusId;
    private bool keyboardBusCreated;
    private ViiperDevice? keyboardDevice;
    private ViiperDeviceStream? keyboardStream;
    private byte[]? lastKeyboardPacket;

    private async Task StartKeyboardOutputAsync(CancellationToken token)
    {
        keyboardBusId = await client.BusCreateAsync(token).ConfigureAwait(false);
        keyboardBusCreated = true;
        progress.Report("[KEYBOARD_HID] created dedicated VIIPER bus=" + keyboardBusId);
        keyboardDevice = await client.AddDeviceAsync(keyboardBusId, "keyboard", null, token).ConfigureAwait(false);
        progress.Report("[KEYBOARD_HID] exported device bus=" + keyboardDevice.BusId +
                        " dev=" + keyboardDevice.DevId + " vid=" + keyboardDevice.Vid + " pid=" + keyboardDevice.Pid);
        keyboardStream = await client.OpenStreamAsync(keyboardDevice.BusId, keyboardDevice.DevId, token).ConfigureAwait(false);
        var attached = await ControllerEnumerationDiagnostics.EnsureSingleUsbipAttachmentAsync(
            keyboardDevice, client.Host, client.Port, token).ConfigureAwait(false);
        foreach (string line in attached.Lines) progress.Report(line);
        if (attached.FinalPortCount != 1)
            throw new InvalidOperationException("VIIPER 虚拟键盘 USB/IP 挂载失败，端口数=" + attached.FinalPortCount);
        lastKeyboardPacket = null;
        await PublishKeyboardStateAsync(token).ConfigureAwait(false);
        progress.Report("[KEYBOARD_HID] ready=true transport=USB_HID");
    }

    private async Task PublishKeyboardStateAsync(CancellationToken token)
    {
        ViiperDeviceStream? active = keyboardStream;
        if (active == null) return;
        byte[] packet = KeyboardOutputMapper.BuildViiperInputPacket();
        if (lastKeyboardPacket != null && packet.AsSpan().SequenceEqual(lastKeyboardPacket)) return;
        await active.WriteAsync(packet, token).ConfigureAwait(false);
        lastKeyboardPacket = packet;
    }

    private async Task StopKeyboardOutputAsync(CancellationToken token)
    {
        ViiperDeviceStream? activeStream = keyboardStream;
        keyboardStream = null;
        if (activeStream != null)
        {
            try { await activeStream.WriteAsync([0, 0], token).ConfigureAwait(false); } catch { }
            await activeStream.DisposeAsync().ConfigureAwait(false);
        }
        if (keyboardDevice != null)
        {
            try
            {
                var lines = await ControllerEnumerationDiagnostics.DetachViiperDeviceAsync(
                    keyboardDevice, client.Host, client.Port, token).ConfigureAwait(false);
                foreach (string line in lines) progress.Report(line);
            }
            catch (Exception ex) { progress.Report("[KEYBOARD_HID] detach warning: " + ex.Message); }
            try
            {
                await client.RemoveDeviceAsync(keyboardDevice.BusId, keyboardDevice.DevId, token).ConfigureAwait(false);
                progress.Report("[KEYBOARD_HID] removed device " + keyboardDevice.DevId);
            }
            catch (Exception ex) { progress.Report("[KEYBOARD_HID] remove warning: " + ex.Message); }
            keyboardDevice = null;
        }
        if (keyboardBusCreated)
        {
            try
            {
                await client.RemoveBusAsync(keyboardBusId, token).ConfigureAwait(false);
                progress.Report("[KEYBOARD_HID] removed bus " + keyboardBusId);
            }
            catch (Exception ex) { progress.Report("[KEYBOARD_HID] bus cleanup warning: " + ex.Message); }
            keyboardBusCreated = false;
        }
        lastKeyboardPacket = null;
    }
}
