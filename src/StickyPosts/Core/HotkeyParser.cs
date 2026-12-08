using System.Text;
using System.Windows.Input;
using StickyPosts.Models;

namespace StickyPosts.Core;

public enum HotkeyKind
{
    Global,
    Focused
}

public readonly record struct ValidationResult(bool IsValid, string? ErrorMessage)
{
    public static ValidationResult Ok() => new(true, null);
    public static ValidationResult Fail(string message) => new(false, message);
}

public static class HotkeyParser
{
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;

    private static readonly Dictionary<string, Key> KeyAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Del"] = Key.Delete,
        ["Esc"] = Key.Escape,
        ["Ins"] = Key.Insert,
        ["PgUp"] = Key.PageUp,
        ["PgDn"] = Key.PageDown,
    };

    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('+');
        var modifiers = ModifierKeys.None;
        Key? key = null;

        foreach (var raw in parts)
        {
            var token = raw.Trim();
            if (token.Length == 0)
            {
                return false;
            }

            if (TryParseModifier(token, out var mod))
            {
                modifiers |= mod;
                continue;
            }

            if (key is not null)
            {
                return false;
            }

            if (!TryParseKey(token, out var parsedKey) || IsModifierKey(parsedKey))
            {
                return false;
            }

            key = parsedKey;
        }

        if (key is null)
        {
            return false;
        }

        hotkey = new Hotkey(modifiers, key.Value);
        return true;
    }

    public static Hotkey Parse(string text)
    {
        if (!TryParse(text, out var hotkey))
        {
            throw new FormatException($"Invalid hotkey string: '{text}'.");
        }

        return hotkey;
    }

    public static string Format(Hotkey hotkey)
    {
        var sb = new StringBuilder();
        if (hotkey.Modifiers.HasFlag(ModifierKeys.Control))
        {
            sb.Append("Ctrl+");
        }
        if (hotkey.Modifiers.HasFlag(ModifierKeys.Alt))
        {
            sb.Append("Alt+");
        }
        if (hotkey.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            sb.Append("Shift+");
        }
        if (hotkey.Modifiers.HasFlag(ModifierKeys.Windows))
        {
            sb.Append("Win+");
        }

        sb.Append(FormatKeyName(hotkey.Key));
        return sb.ToString();
    }

    public static (uint fsModifiers, uint vk) ToWin32(Hotkey hotkey)
    {
        uint fsModifiers = ModNoRepeat;
        if (hotkey.Modifiers.HasFlag(ModifierKeys.Alt))
        {
            fsModifiers |= ModAlt;
        }
        if (hotkey.Modifiers.HasFlag(ModifierKeys.Control))
        {
            fsModifiers |= ModControl;
        }
        if (hotkey.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            fsModifiers |= ModShift;
        }
        if (hotkey.Modifiers.HasFlag(ModifierKeys.Windows))
        {
            fsModifiers |= ModWin;
        }

        var vk = (uint)KeyInterop.VirtualKeyFromKey(hotkey.Key);
        return (fsModifiers, vk);
    }

    public static ValidationResult Validate(Hotkey hk, HotkeyKind kind)
    {
        if (hk.Key == Key.None || IsModifierKey(hk.Key))
        {
            return ValidationResult.Fail("Choose a non-modifier key for the shortcut.");
        }

        var hasRequiredModifier =
            hk.Modifiers.HasFlag(ModifierKeys.Control) ||
            hk.Modifiers.HasFlag(ModifierKeys.Alt) ||
            hk.Modifiers.HasFlag(ModifierKeys.Windows);

        if (!hasRequiredModifier)
        {
            return ValidationResult.Fail("Shortcut must include Ctrl, Alt, or Win (Shift alone is not allowed).");
        }

        if (IsSystemReserved(hk))
        {
            return ValidationResult.Fail($"'{Format(hk)}' is reserved by Windows.");
        }

        if (kind == HotkeyKind.Focused && IsTextEditingCombo(hk))
        {
            return ValidationResult.Fail($"'{Format(hk)}' is reserved for text editing inside notes.");
        }

        return ValidationResult.Ok();
    }

    public static Hotkey? FromKeyEvent(KeyEventArgs e)
    {
        var realKey = e.Key == Key.System
            ? e.SystemKey
            : e.Key == Key.ImeProcessed
                ? e.ImeProcessedKey
                : e.Key;

        if (realKey == Key.None || IsModifierKey(realKey))
        {
            return null;
        }

        return new Hotkey(Keyboard.Modifiers, realKey);
    }

    public static bool HasConflicts(AppSettings settings, out string message)
    {
        var entries = new (string Label, string Raw)[]
        {
            ("New Note", settings.NewNoteGlobalHotkey),
            ("Duplicate Note", settings.DuplicateNoteShortcut),
            ("Pin / Unpin Note", settings.PinNoteShortcut),
            ("Delete Note", settings.DeleteNoteShortcut),
        };

        var seen = new Dictionary<Hotkey, string>();
        foreach (var (label, raw) in entries)
        {
            if (!TryParse(raw, out var hk))
            {
                message = $"'{label}' does not have a valid shortcut.";
                return true;
            }

            if (seen.TryGetValue(hk, out var existingLabel))
            {
                message = $"'{label}' and '{existingLabel}' cannot use the same shortcut ({Format(hk)}).";
                return true;
            }

            seen[hk] = label;
        }

        message = "";
        return false;
    }

    public static bool IsModifierKey(Key key) => key is
        Key.LeftCtrl or Key.RightCtrl or
        Key.LeftAlt or Key.RightAlt or
        Key.LeftShift or Key.RightShift or
        Key.LWin or Key.RWin or
        Key.System or Key.ImeProcessed or Key.DeadCharProcessed or Key.NoName;

    private static bool TryParseModifier(string token, out ModifierKeys modifier)
    {
        switch (token.ToLowerInvariant())
        {
            case "ctrl":
            case "control":
                modifier = ModifierKeys.Control;
                return true;
            case "alt":
                modifier = ModifierKeys.Alt;
                return true;
            case "shift":
                modifier = ModifierKeys.Shift;
                return true;
            case "win":
            case "windows":
                modifier = ModifierKeys.Windows;
                return true;
            default:
                modifier = ModifierKeys.None;
                return false;
        }
    }

    private static bool TryParseKey(string token, out Key key)
    {
        if (token.Length == 1 && token[0] is >= '0' and <= '9')
        {
            key = Key.D0 + (token[0] - '0');
            return true;
        }

        if (KeyAliases.TryGetValue(token, out key))
        {
            return true;
        }

        // Prevent numeric strings like "999" from binding via Enum.TryParse.
        if (int.TryParse(token, out _))
        {
            key = Key.None;
            return false;
        }

        return Enum.TryParse(token, ignoreCase: true, out key) &&
               Enum.IsDefined(key) &&
               key != Key.None;
    }

    private static string FormatKeyName(Key key)
    {
        if (key is >= Key.D0 and <= Key.D9)
        {
            return ((char)('0' + (key - Key.D0))).ToString();
        }

        return key.ToString();
    }

    private static bool IsSystemReserved(Hotkey hk)
    {
        if (hk.Modifiers == ModifierKeys.Alt && hk.Key is Key.Tab or Key.F4 or Key.Escape)
        {
            return true;
        }

        if (hk.Modifiers == (ModifierKeys.Alt | ModifierKeys.Shift) && hk.Key == Key.Tab)
        {
            return true;
        }

        if (hk.Modifiers == ModifierKeys.Control && hk.Key == Key.Escape)
        {
            return true;
        }

        if (hk.Modifiers == (ModifierKeys.Control | ModifierKeys.Alt) && hk.Key == Key.Delete)
        {
            return true;
        }

        if (hk.Modifiers.HasFlag(ModifierKeys.Windows) && hk.Key is >= Key.A and <= Key.Z)
        {
            return true;
        }

        return false;
    }

    private static bool IsTextEditingCombo(Hotkey hk)
    {
        if (hk.Modifiers == ModifierKeys.Control && hk.Key is
            Key.A or Key.C or Key.V or Key.X or Key.Z or Key.Y or
            Key.Back or Key.Delete or Key.Insert)
        {
            return true;
        }

        if (hk.Modifiers == ModifierKeys.Shift && hk.Key is Key.Insert or Key.Delete)
        {
            return true;
        }

        if ((hk.Modifiers == ModifierKeys.Control || hk.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) &&
            hk.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End)
        {
            return true;
        }

        return false;
    }
}
