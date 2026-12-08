using System.Windows.Input;
using StickyPosts.Core;
using StickyPosts.Models;

namespace StickyPosts.Tests;

public sealed class HotkeyParserTests
{
    [Theory]
    [InlineData("Ctrl+Alt+N", ModifierKeys.Control | ModifierKeys.Alt, Key.N, "Ctrl+Alt+N")]
    [InlineData("ctrl + shift + delete", ModifierKeys.Control | ModifierKeys.Shift, Key.Delete, "Ctrl+Shift+Delete")]
    [InlineData("Win+Shift+F1", ModifierKeys.Windows | ModifierKeys.Shift, Key.F1, "Shift+Win+F1")]
    [InlineData("Ctrl+1", ModifierKeys.Control, Key.D1, "Ctrl+1")]
    public void TryParse_ValidStrings_ParsesAndRoundTrips(
        string input,
        ModifierKeys expectedModifiers,
        Key expectedKey,
        string expectedFormatted)
    {
        var ok = HotkeyParser.TryParse(input, out var hk);

        Assert.True(ok);
        Assert.Equal(expectedModifiers, hk.Modifiers);
        Assert.Equal(expectedKey, hk.Key);

        var formatted = HotkeyParser.Format(hk);
        Assert.Equal(expectedFormatted, formatted);
        Assert.Equal(hk, HotkeyParser.Parse(formatted));
    }

    [Theory]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+A+B")]
    [InlineData("")]
    [InlineData("   ")]
    public void TryParse_MalformedStrings_ReturnsFalse(string input)
    {
        Assert.False(HotkeyParser.TryParse(input, out _));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("Delete")]
    [InlineData("Shift+A")]
    public void Validate_MissingPrimaryModifier_IsRejected(string input)
    {
        Assert.True(HotkeyParser.TryParse(input, out var hk));
        Assert.False(HotkeyParser.Validate(hk, HotkeyKind.Global).IsValid);
        Assert.False(HotkeyParser.Validate(hk, HotkeyKind.Focused).IsValid);
    }

    [Fact]
    public void ToWin32_MapsModifiersAndIncludesNoRepeat()
    {
        var hk = HotkeyParser.Parse("Ctrl+Alt+Shift+Win+N");
        var (fsModifiers, vk) = HotkeyParser.ToWin32(hk);

        const uint modAlt = 0x0001;
        const uint modControl = 0x0002;
        const uint modShift = 0x0004;
        const uint modWin = 0x0008;
        const uint modNoRepeat = 0x4000;

        Assert.Equal(modAlt | modControl | modShift | modWin | modNoRepeat, fsModifiers);
        Assert.Equal((uint)KeyInterop.VirtualKeyFromKey(Key.N), vk);
    }

    [Fact]
    public void Validate_FocusedMode_RejectsTextEditingCombosAndAcceptsCtrlShiftDelete()
    {
        Assert.False(HotkeyParser.Validate(HotkeyParser.Parse("Ctrl+C"), HotkeyKind.Focused).IsValid);
        Assert.False(HotkeyParser.Validate(HotkeyParser.Parse("Ctrl+Delete"), HotkeyKind.Focused).IsValid);
        Assert.True(HotkeyParser.Validate(HotkeyParser.Parse("Ctrl+Shift+Delete"), HotkeyKind.Focused).IsValid);
    }

    [Fact]
    public void Validate_GlobalMode_RejectsSystemReservedAndAcceptsWinShiftF1()
    {
        Assert.False(HotkeyParser.Validate(HotkeyParser.Parse("Alt+F4"), HotkeyKind.Global).IsValid);
        Assert.False(HotkeyParser.Validate(HotkeyParser.Parse("Win+L"), HotkeyKind.Global).IsValid);
        Assert.True(HotkeyParser.Validate(HotkeyParser.Parse("Win+Shift+F1"), HotkeyKind.Global).IsValid);
    }

    [Fact]
    public void HasConflicts_CatchesDuplicates()
    {
        var settings = new AppSettings
        {
            NewNoteGlobalHotkey = "Ctrl+Alt+N",
            DuplicateNoteShortcut = "Ctrl+D",
            PinNoteShortcut = "Ctrl+D",
            DeleteNoteShortcut = "Ctrl+Shift+Delete",
        };

        var hasConflicts = HotkeyParser.HasConflicts(settings, out var message);
        Assert.True(hasConflicts);
        Assert.Contains("Ctrl+D", message);
    }
}
