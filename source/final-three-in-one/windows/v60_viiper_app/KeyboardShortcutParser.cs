using System;
using System.Collections.Generic;
using System.Linq;

namespace Y700Switch2V60Viiper;

internal static class KeyboardShortcutParser
{
    private static readonly Dictionary<string, ushort> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Backspace"]=0x08, ["Tab"]=0x09, ["Enter"]=0x0D, ["Return"]=0x0D,
        ["Shift"]=0x10, ["Ctrl"]=0x11, ["Control"]=0x11, ["Alt"]=0x12,
        ["Pause"]=0x13, ["CapsLock"]=0x14, ["Esc"]=0x1B, ["Escape"]=0x1B,
        ["Space"]=0x20, ["PageUp"]=0x21, ["PageDown"]=0x22, ["End"]=0x23, ["Home"]=0x24,
        ["Left"]=0x25, ["Up"]=0x26, ["Right"]=0x27, ["Down"]=0x28,
        ["Insert"]=0x2D, ["Delete"]=0x2E, ["Win"]=0x5B, ["Windows"]=0x5B,
        ["Num0"]=0x60, ["Num1"]=0x61, ["Num2"]=0x62, ["Num3"]=0x63, ["Num4"]=0x64,
        ["Num5"]=0x65, ["Num6"]=0x66, ["Num7"]=0x67, ["Num8"]=0x68, ["Num9"]=0x69,
        ["Multiply"]=0x6A, ["Add"]=0x6B, ["Subtract"]=0x6D, ["Decimal"]=0x6E, ["Divide"]=0x6F,
        ["NumLock"]=0x90, ["ScrollLock"]=0x91, ["PrintScreen"]=0x2C,
        ["LCtrl"]=0xA2, ["RCtrl"]=0xA3, ["LShift"]=0xA0, ["RShift"]=0xA1,
        ["LAlt"]=0xA4, ["RAlt"]=0xA5, ["RWin"]=0x5C,
        ["Semicolon"]=0xBA, ["Equals"]=0xBB, ["Comma"]=0xBC, ["Minus"]=0xBD,
        ["Period"]=0xBE, ["Slash"]=0xBF, ["Backtick"]=0xC0, ["LeftBracket"]=0xDB,
        ["Backslash"]=0xDC, ["RightBracket"]=0xDD, ["Apostrophe"]=0xDE, ["Plus"]=0xBB
    };
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        if (!TryParse(value, out var keys)) return "";
        return string.Join("+", keys.Select(NameOf));
    }
    public static bool TryParse(string? value, out ushort[] keys)
    {
        keys = [];
        if (string.IsNullOrWhiteSpace(value)) return false;
        var parsed = new List<ushort>();
        foreach (string token in value.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            ushort key;
            if (token.Length == 1 && char.IsAsciiLetterOrDigit(token[0]))
                key = (ushort)char.ToUpperInvariant(token[0]);
            else if (token.Length is >= 2 and <= 3 && (token[0] is 'F' or 'f') &&
                ushort.TryParse(token.AsSpan(1), out ushort fn) && fn is >= 1 and <= 24)
                key = (ushort)(0x70 + fn - 1);
            else if (!Named.TryGetValue(token, out key)) return false;
            if (parsed.Contains(key)) return false;
            parsed.Add(key);
        }
        if (parsed.Count == 0 || parsed.Count > 5) return false;
        var modifiers = parsed.Where(IsModifier).OrderBy(ModifierOrder).ToArray();
        var ordinary = parsed.Where(k => !IsModifier(k)).ToArray();
        if (ordinary.Length != 1) return false;
        keys = modifiers.Concat(ordinary).ToArray();
        return true;
    }
    public static bool IsModifier(ushort key) => key is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or 0xA0 or 0xA1 or 0xA2 or 0xA3 or 0xA4 or 0xA5;
    // Windows evaluates a shortcut when its non-modifier key goes down. Modifiers
    // must therefore be pressed first and released last.
    public static ushort[] OrderForKeyDown(IEnumerable<ushort> keys) =>
        keys.OrderByDescending(IsModifier).ThenBy(ModifierOrder).ToArray();
    public static ushort[] OrderForKeyUp(IEnumerable<ushort> keys) =>
        keys.OrderBy(IsModifier).ThenByDescending(ModifierOrder).ToArray();
    public static bool IsExtendedKey(ushort key) => key is >= 0x21 and <= 0x2E or
        0x5B or 0x5C or 0x6F or 0x90 or 0xA3 or 0xA5;
    public static int ModifierOrder(ushort key) => key switch { 0x11 or 0xA2 or 0xA3 => 0, 0x12 or 0xA4 or 0xA5 => 1, 0x10 or 0xA0 or 0xA1 => 2, _ => 3 };
    public static string NameOf(ushort key)
    {
        if (key is >= 0x41 and <= 0x5A) return ((char)key).ToString();
        if (key is >= 0x30 and <= 0x39) return ((char)key).ToString();
        if (key is >= 0x70 and <= 0x87) return "F" + (key - 0x70 + 1);
        return Named.FirstOrDefault(pair => pair.Value == key).Key ?? "VK" + key;
    }
}
