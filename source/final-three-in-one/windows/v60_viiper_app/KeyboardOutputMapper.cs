using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace Y700Switch2V60Viiper;

// Each session owns a logical key set; process-wide reference counts keep
// one controller from releasing a key still held by another controller.
internal sealed class KeyboardOutputMapper : IDisposable
{
    private readonly HashSet<ushort> held = [];
    private static readonly object Gate = new();
    private static readonly Dictionary<ushort, int> RefCounts = [];
    private bool disposed;
    public void Apply(GamepadButtons buttons, FaceButtonProfile profile)
    {
        if (disposed) return;
        var next = new HashSet<ushort>();
        foreach (var source in FaceButtonProfile.KeyboardSources)
        {
            if ((buttons & source) == 0) continue;
            if (!KeyboardShortcutParser.TryParse(profile.KeyboardShortcutOf(source), out var chord)) continue;
            foreach (ushort key in chord) next.Add(key);
        }
        Transition(next);
    }
    public void Reset() => Transition([]);
    private void Transition(HashSet<ushort> next)
    {
        lock (Gate)
        {
            foreach (ushort key in KeyboardShortcutParser.OrderForKeyUp(held.Except(next)))
                Release(key);
            foreach (ushort key in KeyboardShortcutParser.OrderForKeyDown(next.Except(held)))
                Acquire(key);
            held.Clear();
            held.UnionWith(next);
        }
    }
    private static void Acquire(ushort key)
    {
        int count = RefCounts.GetValueOrDefault(key);
        if (count == 0) Send(key, keyUp: false);
        RefCounts[key] = count + 1;
    }
    private static void Release(ushort key)
    {
        if (!RefCounts.TryGetValue(key, out int count)) return;
        if (count <= 1) { RefCounts.Remove(key); Send(key, keyUp: true); }
        else RefCounts[key] = count - 1;
    }
    private static void Send(ushort key, bool keyUp)
    {
        const uint KeyUp = 0x0002;
        const uint ExtendedKey = 0x0001;
        uint flags = (keyUp ? KeyUp : 0u) |
            (KeyboardShortcutParser.IsExtendedKey(key) ? ExtendedKey : 0u);
        var input = new INPUT { type = 1, U = new InputUnion
            { ki = new KEYBDINPUT { wVk = key, dwFlags = flags } } };
        uint sent = SendInput(1, [input], Marshal.SizeOf<INPUT>());
        if (sent != 1)
            System.Diagnostics.Trace.WriteLine($"[KEYBOARD_SENDINPUT] failed vk=0x{key:X2} key_up={keyUp} sent={sent} win32={Marshal.GetLastWin32Error()}");
    }
    public void Dispose()
    {
        if (disposed) return;
        Reset();
        disposed = true;
    }
    [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint type; public InputUnion U; }
    [StructLayout(LayoutKind.Explicit)] private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }
    // Native MOUSEINPUT uses 32-bit LONG coordinates; only dwExtraInfo is pointer-sized.
    // Using nint for dx/dy makes INPUT too large on x64, so SendInput rejects it.
    // Keeping the native layout exact yields sizeof(INPUT)=40 on x64 and 28 on x86.
    [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT
    { public int dx, dy; public uint mouseData, dwFlags, time; public nint dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] private struct KEYBDINPUT
    { public ushort wVk, wScan; public uint dwFlags, time; public nint dwExtraInfo; }
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint cInputs, INPUT[] pInputs, int cbSize);
}
