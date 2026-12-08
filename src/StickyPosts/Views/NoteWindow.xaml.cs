using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using StickyPosts.Core;
using StickyPosts.Models;
using StickyPosts.Services;

namespace StickyPosts.Views;

public partial class NoteWindow : Window
{
    private const double FoldSize = 18.0;

    private readonly StickyNote _note;
    private readonly NoteWindowCoordinator _coordinator;
    private AppSettings _settings;
    private bool _initializing = true;
    private bool _modalOpen;
    private double _currentTargetOpacity = 1.0;

    public NoteWindow(StickyNote note, AppSettings settings, NoteWindowCoordinator coordinator)
    {
        _note = note;
        _settings = settings;
        _coordinator = coordinator;

        InitializeComponent();

        Left = note.Left;
        Top = note.Top;
        Width = Math.Max(StickyNote.MinWidth, note.Width);
        Height = Math.Max(StickyNote.MinHeight, note.Height);
        Topmost = note.IsPinned;
        NoteTextBox.Text = note.Text;

        BuildColorSubmenu();
        ApplyPalette();
        ApplyPinState();
        ApplyLockState();
        UpdatePaperGeometry();

        _initializing = false;
        UpdateIdleOpacity(animate: false);
    }

    public Guid NoteId => _note.Id;

    public void FocusEditor()
    {
        NoteTextBox.Focus();
        NoteTextBox.CaretIndex = NoteTextBox.Text.Length;
    }

    public void ApplySettings(AppSettings settings)
    {
        _settings = settings;
        UpdateIdleOpacity(animate: true);
    }

    public void SetModalOpen(bool modalOpen)
    {
        _modalOpen = modalOpen;
        UpdateIdleOpacity(animate: true);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        // Hide from Alt+Tab by adding WS_EX_TOOLWINDOW.
        var exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GwlExStyle);
        NativeMethods.SetWindowLongPtr(
            hwnd,
            NativeMethods.GwlExStyle,
            new IntPtr(exStyle.ToInt64() | NativeMethods.WsExToolWindow));

        // Ensure visible in physical pixel space (PerMonitorV2).
        if (NativeMethods.GetWindowRect(hwnd, out var rawRect))
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            var scaleX = dpi.DpiScaleX <= 0 ? 1.0 : dpi.DpiScaleX;
            var scaleY = dpi.DpiScaleY <= 0 ? 1.0 : dpi.DpiScaleY;

            var currentPx = new Rect(
                rawRect.Left,
                rawRect.Top,
                rawRect.Right - rawRect.Left,
                rawRect.Bottom - rawRect.Top);

            var workAreasPx = System.Windows.Forms.Screen.AllScreens
                .Select(s => new Rect(s.WorkingArea.X, s.WorkingArea.Y, s.WorkingArea.Width, s.WorkingArea.Height))
                .ToArray();

            var clampedPx = PlacementHelper.EnsureVisible(
                currentPx,
                workAreasPx,
                stripHeight: 40.0 * scaleY,
                margin: StickyNote.Margin * scaleX,
                minWidth: StickyNote.MinWidth * scaleX,
                minHeight: StickyNote.MinHeight * scaleY);

            if (Math.Abs(clampedPx.Left - currentPx.Left) > 0.5 ||
                Math.Abs(clampedPx.Top - currentPx.Top) > 0.5 ||
                Math.Abs(clampedPx.Width - currentPx.Width) > 0.5 ||
                Math.Abs(clampedPx.Height - currentPx.Height) > 0.5)
            {
                NativeMethods.SetWindowPos(
                    hwnd,
                    IntPtr.Zero,
                    (int)Math.Round(clampedPx.Left),
                    (int)Math.Round(clampedPx.Top),
                    (int)Math.Round(clampedPx.Width),
                    (int)Math.Round(clampedPx.Height),
                    NativeMethods.SwpNoZOrder | NativeMethods.SwpNoActivate);

                if (!_note.IsLocked)
                {
                    _coordinator.UpdateBounds(this, Left, Top, Width, Height);
                }
            }
        }
    }

    private void BuildColorSubmenu()
    {
        ColorSubmenu.Items.Clear();
        foreach (var swatch in NotePalette.All)
        {
            var item = new MenuItem
            {
                Header = swatch.DisplayName,
                Tag = swatch.Key,
                IsCheckable = true,
                IsChecked = string.Equals(swatch.Key, NotePalette.Get(_note.ColorKey).Key, StringComparison.OrdinalIgnoreCase),
            };
            item.Click += (_, _) =>
            {
                _coordinator.SetColor(this, swatch.Key);
                ApplyPalette();
            };
            ColorSubmenu.Items.Add(item);
        }
    }

    private void ApplyPalette()
    {
        var palette = NotePalette.Get(_note.ColorKey);
        var bodyBrush = new SolidColorBrush(palette.Body);
        var stripBrush = new SolidColorBrush(palette.Strip);

        PaperPath.Fill = bodyBrush;
        ShadowPath.Fill = bodyBrush;
        TopStrip.Background = stripBrush;
        LockedBorderPath.Stroke = stripBrush;

        FoldPath.Fill = new LinearGradientBrush(
            palette.FoldHighlight,
            palette.FoldShadow,
            new Point(0, 0),
            new Point(0.5, 0.5));

        foreach (MenuItem item in ColorSubmenu.Items)
        {
            item.IsChecked = string.Equals(item.Tag as string, palette.Key, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void ApplyPinState()
    {
        Topmost = _note.IsPinned;
        PinMenuItem.IsChecked = _note.IsPinned;
        PinButton.Content = _note.IsPinned ? "\uE718" : "\uE840";
        PinButton.ToolTip = _note.IsPinned ? "Unpin (Always on Top)" : "Pin Always on Top";
        PinnedBadge.Visibility = _note.IsPinned ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyLockState()
    {
        var locked = _note.IsLocked;

        LockMenuItem.IsChecked = locked;
        LockButton.Content = locked ? "\uE72E" : "\uE785";
        LockButton.ToolTip = locked ? "Unlock Note" : "Lock Note";
        LockedBadge.Visibility = locked ? Visibility.Visible : Visibility.Collapsed;
        LockedBorderPath.Visibility = locked ? Visibility.Visible : Visibility.Collapsed;

        NoteTextBox.IsReadOnly = locked;
        NoteTextBox.IsReadOnlyCaretVisible = false;

        ResizeThumb.IsEnabled = !locked;
        ResizeThumb.Cursor = locked ? Cursors.Arrow : Cursors.SizeNWSE;

        DeleteButton.IsEnabled = !locked;
        DeleteMenuItem.IsEnabled = !locked;
    }

    private void UpdatePaperGeometry()
    {
        var w = Math.Max(0, ActualWidth - 2 * StickyNote.Margin);
        var h = Math.Max(0, ActualHeight - 2 * StickyNote.Margin);
        if (w <= FoldSize || h <= FoldSize)
        {
            return;
        }

        var figure = new PathFigure
        {
            StartPoint = new Point(0, 0),
            IsClosed = true,
            IsFilled = true,
        };
        figure.Segments.Add(new LineSegment(new Point(w, 0), isStroked: true));
        figure.Segments.Add(new LineSegment(new Point(w, h - FoldSize), isStroked: true));
        figure.Segments.Add(new LineSegment(new Point(w - FoldSize, h), isStroked: true));
        figure.Segments.Add(new LineSegment(new Point(0, h), isStroked: true));

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();

        PaperPath.Data = geometry;
        ShadowPath.Data = geometry;
        LockedBorderPath.Data = geometry;
    }

    private void UpdateIdleOpacity(bool animate)
    {
        var engaged = IsMouseOver || IsActive || PaperContextMenu.IsOpen || _modalOpen;
        var target = !_settings.IdleTransparencyEnabled || engaged
            ? 1.0
            : _settings.IdleOpacity;

        _currentTargetOpacity = target;

        if (!animate)
        {
            BeginAnimation(OpacityProperty, null);
            Opacity = target;
            return;
        }

        var anim = new DoubleAnimation(target, TimeSpan.FromMilliseconds(150))
        {
            FillBehavior = FillBehavior.HoldEnd,
        };
        anim.Completed += (_, _) =>
        {
            if (Math.Abs(_currentTargetOpacity - target) < 0.001)
            {
                BeginAnimation(OpacityProperty, null);
                Opacity = target;
            }
        };
        BeginAnimation(OpacityProperty, anim);
    }

    private void AnimateToolbar(bool show)
    {
        var targetToolbar = show ? 1.0 : 0.0;
        var targetStatus = show ? 0.0 : 0.60;

        ToolbarPanel.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(targetToolbar, TimeSpan.FromMilliseconds(120)));
        StatusIndicators.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(targetStatus, TimeSpan.FromMilliseconds(120)));
    }

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdatePaperGeometry();
    }

    private void OnWindowMouseEnter(object sender, MouseEventArgs e)
    {
        AnimateToolbar(show: true);
        UpdateIdleOpacity(animate: true);
    }

    private void OnWindowMouseLeave(object sender, MouseEventArgs e)
    {
        AnimateToolbar(show: false);
        UpdateIdleOpacity(animate: true);
    }

    private void OnWindowActivated(object? sender, EventArgs e)
    {
        UpdateIdleOpacity(animate: true);
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        UpdateIdleOpacity(animate: true);
    }

    private void OnContextMenuOpened(object sender, RoutedEventArgs e)
    {
        UpdateIdleOpacity(animate: true);
    }

    private void OnContextMenuClosed(object sender, RoutedEventArgs e)
    {
        UpdateIdleOpacity(animate: true);
    }

    private void OnTopStripMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_note.IsLocked || e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        try
        {
            DragMove();
            _coordinator.UpdateBounds(this, Left, Top, Width, Height);
        }
        catch (InvalidOperationException)
        {
            // DragMove can throw if the left button was released before entering the move loop.
        }
    }

    private void OnResizeDragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_note.IsLocked)
        {
            return;
        }

        Width = Math.Max(StickyNote.MinWidth, Width + e.HorizontalChange);
        Height = Math.Max(StickyNote.MinHeight, Height + e.VerticalChange);
    }

    private void OnResizeDragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (_note.IsLocked)
        {
            return;
        }

        _coordinator.UpdateBounds(this, Left, Top, Width, Height);
    }

    private void OnNoteTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_initializing || _note.IsLocked)
        {
            return;
        }

        _coordinator.UpdateText(this, NoteTextBox.Text);
    }

    private void OnNewNoteClick(object sender, RoutedEventArgs e)
    {
        _coordinator.CreateNote();
    }

    private void OnDuplicateClick(object sender, RoutedEventArgs e)
    {
        _coordinator.Duplicate(this);
    }

    private void OnPinButtonClick(object sender, RoutedEventArgs e)
    {
        TogglePin();
    }

    private void OnPinMenuClick(object sender, RoutedEventArgs e)
    {
        TogglePin();
    }

    private void TogglePin()
    {
        _coordinator.SetPinned(this, !_note.IsPinned);
        ApplyPinState();
    }

    private void OnLockButtonClick(object sender, RoutedEventArgs e)
    {
        ToggleLock();
    }

    private void OnLockMenuClick(object sender, RoutedEventArgs e)
    {
        ToggleLock();
    }

    private void ToggleLock()
    {
        _coordinator.SetLocked(this, !_note.IsLocked);
        ApplyLockState();
    }

    private void OnSettingsMenuClick(object sender, RoutedEventArgs e)
    {
        _coordinator.RequestOpenSettings();
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        _coordinator.RequestDelete(this);
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var pressed = HotkeyParser.FromKeyEvent(e);
        if (pressed is null)
        {
            return;
        }

        if (HotkeyParser.TryParse(_settings.DuplicateNoteShortcut, out var dup) && pressed.Value == dup)
        {
            _coordinator.Duplicate(this);
            e.Handled = true;
            return;
        }

        if (HotkeyParser.TryParse(_settings.PinNoteShortcut, out var pin) && pressed.Value == pin)
        {
            TogglePin();
            e.Handled = true;
            return;
        }

        if (HotkeyParser.TryParse(_settings.DeleteNoteShortcut, out var del) && pressed.Value == del)
        {
            if (!_note.IsLocked)
            {
                _coordinator.RequestDelete(this);
                e.Handled = true;
            }
        }
    }
}
