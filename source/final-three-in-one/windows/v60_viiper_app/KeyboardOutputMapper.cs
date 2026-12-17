using System;
using System.Collections.Generic;
using System.Linq;

namespace Y700Switch2V60Viiper;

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
            foreach (ushort key in KeyboardShortcutParser.OrderForKeyUp(held.Except(next))) Release(key);
            foreach (ushort key in KeyboardShortcutParser.OrderForKeyDown(next.Except(held))) Acquire(key);
            held.Clear();
            held.UnionWith(next);
        }
    }

    private static void Acquire(ushort key) => RefCounts[key] = RefCounts.GetValueOrDefault(key) + 1;
    private static void Release(ushort key)
    {
        if (!RefCounts.TryGetValue(key, out int count)) return;
        if (count <= 1) RefCounts.Remove(key);
        else RefCounts[key] = count - 1;
    }

    // VIIPER wire format: [modifier bitmask][key count][HID usage IDs...].
    public static byte[] BuildViiperInputPacket()
    {
        lock (Gate)
        {
            byte modifiers = 0;
            var usages = new List<byte>();
            foreach (ushort key in RefCounts.Keys.Order())
            {
                if (TryMapModifier(key, out byte modifier)) modifiers |= modifier;
                else if (TryMapVirtualKey(key, out byte usage)) usages.Add(usage);
            }
            byte[] packet = new byte[2 + usages.Count];
            packet[0] = modifiers;
            packet[1] = checked((byte)usages.Count);
            usages.CopyTo(packet, 2);
            return packet;
        }
    }

    private static bool TryMapModifier(ushort key, out byte modifier)
    {
        modifier = key switch
        {
            0x11 or 0xA2 => 0x01, 0x10 or 0xA0 => 0x02,
            0x12 or 0xA4 => 0x04, 0x5B => 0x08,
            0xA3 => 0x10, 0xA1 => 0x20, 0xA5 => 0x40, 0x5C => 0x80,
            _ => 0
        };
        return modifier != 0;
    }

    private static bool TryMapVirtualKey(ushort key, out byte usage)
    {
        if (key is >= 0x41 and <= 0x5A) { usage = (byte)(0x04 + key - 0x41); return true; }
        if (key is >= 0x31 and <= 0x39) { usage = (byte)(0x1E + key - 0x31); return true; }
        if (key == 0x30) { usage = 0x27; return true; }
        if (key is >= 0x70 and <= 0x7B) { usage = (byte)(0x3A + key - 0x70); return true; }
        if (key is >= 0x7C and <= 0x87) { usage = (byte)(0x68 + key - 0x7C); return true; }
        if (key is >= 0x60 and <= 0x69) { usage = key == 0x60 ? (byte)0x62 : (byte)(0x59 + key - 0x61); return true; }
        usage = key switch
        {
            0x08 => 0x2A, 0x09 => 0x2B, 0x0D => 0x28, 0x1B => 0x29,
            0x20 => 0x2C, 0x14 => 0x39, 0x2C => 0x46, 0x13 => 0x48,
            0x2D => 0x49, 0x24 => 0x4A, 0x21 => 0x4B, 0x2E => 0x4C,
            0x23 => 0x4D, 0x22 => 0x4E, 0x27 => 0x4F, 0x25 => 0x50,
            0x28 => 0x51, 0x26 => 0x52, 0x90 => 0x53, 0x6F => 0x54,
            0x6A => 0x55, 0x6D => 0x56, 0x6B => 0x57, 0x6E => 0x63,
            0x91 => 0x47, 0xBA => 0x33, 0xBB => 0x2E, 0xBC => 0x36,
            0xBD => 0x2D, 0xBE => 0x37, 0xBF => 0x38, 0xC0 => 0x35,
            0xDB => 0x2F, 0xDC => 0x31, 0xDD => 0x30, 0xDE => 0x34,
            _ => 0
        };
        return usage != 0;
    }

    public void Dispose()
    {
        if (disposed) return;
        Reset();
        disposed = true;
    }
}
