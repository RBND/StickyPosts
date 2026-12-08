using System.Windows.Interop;
using StickyPosts.Core;

namespace StickyPosts.Services;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int HotkeyId = 0x5354;

    private readonly HwndSource _hwndSource;
    private readonly Action _onHotkeyPressed;
    private Hotkey? _registeredHotkey;
    private bool _isRegistered;
    private bool _isSuspended;
    private bool _disposed;

    public GlobalHotkeyService(Action onHotkeyPressed)
    {
        _onHotkeyPressed = onHotkeyPressed;

        var parameters = new HwndSourceParameters("StickyPosts_HotkeyWindow")
        {
            ParentWindow = NativeMethods.HwndMessage,
            Width = 0,
            Height = 0,
            WindowStyle = 0,
        };

        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);
    }

    public bool TryRegister(Hotkey hotkey, out string? error)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        UnregisterCurrent();
        _registeredHotkey = hotkey;

        if (_isSuspended)
        {
            error = null;
            return true;
        }

        return RegisterInternal(hotkey, out error);
    }

    public void Suspend()
    {
        if (_disposed || _isSuspended)
        {
            return;
        }

        _isSuspended = true;
        UnregisterCurrent();
    }

    public void Resume()
    {
        if (_disposed || !_isSuspended)
        {
            return;
        }

        _isSuspended = false;
        if (_registeredHotkey is { } hk)
        {
            RegisterInternal(hk, out _);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        UnregisterCurrent();
        _hwndSource.RemoveHook(WndProc);
        _hwndSource.Dispose();
    }

    private bool RegisterInternal(Hotkey hotkey, out string? error)
    {
        var (fsModifiers, vk) = HotkeyParser.ToWin32(hotkey);
        if (NativeMethods.RegisterHotKey(_hwndSource.Handle, HotkeyId, fsModifiers, vk))
        {
            _isRegistered = true;
            error = null;
            return true;
        }

        _isRegistered = false;
        error = "That shortcut is already used by another app (or reserved by Windows).";
        return false;
    }

    private void UnregisterCurrent()
    {
        if (_isRegistered && _hwndSource.Handle != IntPtr.Zero)
        {
            NativeMethods.UnregisterHotKey(_hwndSource.Handle, HotkeyId);
            _isRegistered = false;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WmHotkey && wParam.ToInt32() == HotkeyId)
        {
            _onHotkeyPressed();
            handled = true;
        }

        return IntPtr.Zero;
    }
}
