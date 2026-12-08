using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using StickyPosts.Core;

namespace StickyPosts.Views;

public sealed class HotkeyCaptureBox : TextBox
{
    private string _shortcut = "";

    public HotkeyCaptureBox()
    {
        IsReadOnly = true;
        IsUndoEnabled = false;
        ContextMenu = null;
        Cursor = Cursors.Hand;
        VerticalContentAlignment = VerticalAlignment.Center;
    }

    public HotkeyKind Kind { get; set; } = HotkeyKind.Focused;

    public Action? SuspendGlobalHotkey { get; set; }
    public Action? ResumeGlobalHotkey { get; set; }
    public Action<string?>? ErrorOccurred { get; set; }

    public string Shortcut
    {
        get => _shortcut;
        set
        {
            _shortcut = value;
            if (!IsKeyboardFocusWithin)
            {
                Text = _shortcut;
            }
        }
    }

    protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnGotKeyboardFocus(e);
        SuspendGlobalHotkey?.Invoke();
        Text = "Press a shortcut…";
        ErrorOccurred?.Invoke(null);
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        Text = _shortcut;
        ResumeGlobalHotkey?.Invoke();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        e.Handled = true;

        var rawKey = e.Key == Key.System ? e.SystemKey : e.Key;
        if (rawKey == Key.Escape)
        {
            Text = _shortcut;
            ErrorOccurred?.Invoke(null);
            Keyboard.ClearFocus();
            return;
        }

        var captured = HotkeyParser.FromKeyEvent(e);
        if (captured is null)
        {
            return;
        }

        var validation = HotkeyParser.Validate(captured.Value, Kind);
        if (!validation.IsValid)
        {
            Text = _shortcut;
            ErrorOccurred?.Invoke(validation.ErrorMessage);
            return;
        }

        _shortcut = HotkeyParser.Format(captured.Value);
        Text = _shortcut;
        ErrorOccurred?.Invoke(null);
    }
}
