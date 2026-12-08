using StickyPosts.Core;

namespace StickyPosts.Models;

public sealed class AppSettings
{
    public const double MinIdleOpacity = 0.20;
    public const double MaxIdleOpacity = 0.95;
    public const double DefaultIdleOpacity = 0.60;

    public const string DefaultNewNoteGlobalHotkey = "Ctrl+Alt+N";
    public const string DefaultDuplicateNoteShortcut = "Ctrl+D";
    public const string DefaultPinNoteShortcut = "Ctrl+P";
    public const string DefaultDeleteNoteShortcut = "Ctrl+Shift+Delete";

    private double _idleOpacity = DefaultIdleOpacity;

    public int SchemaVersion { get; set; } = 1;
    public bool IdleTransparencyEnabled { get; set; } = true;

    public double IdleOpacity
    {
        get => _idleOpacity;
        set => _idleOpacity = ClampOpacity(value);
    }

    public string NewNoteGlobalHotkey { get; set; } = DefaultNewNoteGlobalHotkey;
    public string DuplicateNoteShortcut { get; set; } = DefaultDuplicateNoteShortcut;
    public string PinNoteShortcut { get; set; } = DefaultPinNoteShortcut;
    public string DeleteNoteShortcut { get; set; } = DefaultDeleteNoteShortcut;
    public bool InstallPromptHandled { get; set; }

    public static double ClampOpacity(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return DefaultIdleOpacity;
        }

        return Math.Clamp(value, MinIdleOpacity, MaxIdleOpacity);
    }

    public AppSettings Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        IdleTransparencyEnabled = IdleTransparencyEnabled,
        IdleOpacity = IdleOpacity,
        NewNoteGlobalHotkey = NewNoteGlobalHotkey,
        DuplicateNoteShortcut = DuplicateNoteShortcut,
        PinNoteShortcut = PinNoteShortcut,
        DeleteNoteShortcut = DeleteNoteShortcut,
        InstallPromptHandled = InstallPromptHandled,
    };

    public void Normalize()
    {
        IdleOpacity = ClampOpacity(IdleOpacity);
        NewNoteGlobalHotkey = NormalizeBinding(NewNoteGlobalHotkey, HotkeyKind.Global, DefaultNewNoteGlobalHotkey);
        DuplicateNoteShortcut = NormalizeBinding(DuplicateNoteShortcut, HotkeyKind.Focused, DefaultDuplicateNoteShortcut);
        PinNoteShortcut = NormalizeBinding(PinNoteShortcut, HotkeyKind.Focused, DefaultPinNoteShortcut);
        DeleteNoteShortcut = NormalizeBinding(DeleteNoteShortcut, HotkeyKind.Focused, DefaultDeleteNoteShortcut);
    }

    private static string NormalizeBinding(string? candidate, HotkeyKind kind, string fallback)
    {
        if (HotkeyParser.TryParse(candidate, out var hk) && HotkeyParser.Validate(hk, kind).IsValid)
        {
            return HotkeyParser.Format(hk);
        }

        return fallback;
    }
}
