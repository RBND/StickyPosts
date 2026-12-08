using System.Drawing.Drawing2D;
using System.Windows.Threading;

namespace StickyPosts.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly NoteWindowCoordinator _coordinator;
    private readonly Action _openSettings;
    private readonly Action _exitApp;

    private readonly System.Windows.Forms.NotifyIcon _notifyIcon;
    private readonly System.Windows.Forms.ContextMenuStrip _menu;
    private readonly System.Windows.Forms.ToolStripMenuItem _showHideItem;
    private readonly System.Drawing.Icon _icon;
    private readonly IntPtr _iconHandle;
    private bool _disposed;

    public TrayIconService(
        Dispatcher dispatcher,
        NoteWindowCoordinator coordinator,
        Action openSettings,
        Action exitApp)
    {
        _dispatcher = dispatcher;
        _coordinator = coordinator;
        _openSettings = openSettings;
        _exitApp = exitApp;

        (_icon, _iconHandle) = LoadTrayIcon();

        _menu = new System.Windows.Forms.ContextMenuStrip();
        var newItem = new System.Windows.Forms.ToolStripMenuItem("New Note");
        newItem.Click += (_, _) => _dispatcher.BeginInvoke(_coordinator.CreateNote);

        _showHideItem = new System.Windows.Forms.ToolStripMenuItem(GetShowHideLabel());
        _showHideItem.Click += (_, _) => _dispatcher.BeginInvoke(_coordinator.ToggleShowHideAll);

        var settingsItem = new System.Windows.Forms.ToolStripMenuItem("Settings…");
        settingsItem.Click += (_, _) => _dispatcher.BeginInvoke(_openSettings);

        var exitItem = new System.Windows.Forms.ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => _dispatcher.BeginInvoke(_exitApp);

        _menu.Items.Add(newItem);
        _menu.Items.Add(_showHideItem);
        _menu.Items.Add(settingsItem);
        _menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        _menu.Items.Add(exitItem);

        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = _icon,
            Text = "StickyPosts",
            ContextMenuStrip = _menu,
            Visible = true,
        };

        _notifyIcon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button != System.Windows.Forms.MouseButtons.Left)
            {
                return;
            }

            _dispatcher.BeginInvoke(() =>
            {
                if (_coordinator.AreNotesHidden)
                {
                    _coordinator.ShowAll();
                }
                else
                {
                    _coordinator.CreateNote();
                }
            });
        };

        _coordinator.NotesVisibilityChanged += OnNotesVisibilityChanged;
    }

    public void ShowBalloon(string title, string text, System.Windows.Forms.ToolTipIcon icon = System.Windows.Forms.ToolTipIcon.Warning)
    {
        if (_disposed)
        {
            return;
        }

        _dispatcher.BeginInvoke(() =>
        {
            if (!_disposed)
            {
                _notifyIcon.ShowBalloonTip(5000, title, text, icon);
            }
        });
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _coordinator.NotesVisibilityChanged -= OnNotesVisibilityChanged;

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _icon.Dispose();
        if (_iconHandle != IntPtr.Zero)
        {
            NativeMethods.DestroyIcon(_iconHandle);
        }
    }

    private void OnNotesVisibilityChanged()
    {
        if (!_disposed)
        {
            _showHideItem.Text = GetShowHideLabel();
        }
    }

    private string GetShowHideLabel() =>
        _coordinator.AreNotesHidden ? "Show All Notes" : "Hide All Notes";

    private static (System.Drawing.Icon Icon, IntPtr Handle) LoadTrayIcon()
    {
        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/StickyPosts.ico"));
            if (streamInfo is not null)
            {
                using var stream = streamInfo.Stream;
                return (new System.Drawing.Icon(stream, 32, 32), IntPtr.Zero);
            }
        }
        catch
        {
            // Fall back to programmatically drawn icon if resource loading fails.
        }

        return CreatePaperIcon();
    }

    private static (System.Drawing.Icon Icon, IntPtr Handle) CreatePaperIcon()
    {
        using var bmp = new System.Drawing.Bitmap(32, 32);
        using var g = System.Drawing.Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(System.Drawing.Color.Transparent);

        const int left = 3;
        const int top = 3;
        const int size = 26;
        const int fold = 7;
        const int stripHeight = 6;

        // Paper body with cut bottom-right corner
        using var paperPath = new GraphicsPath();
        paperPath.AddLines([
            new System.Drawing.Point(left, top),
            new System.Drawing.Point(left + size, top),
            new System.Drawing.Point(left + size, top + size - fold),
            new System.Drawing.Point(left + size - fold, top + size),
            new System.Drawing.Point(left, top + size),
        ]);
        paperPath.CloseFigure();

        using (var bodyBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(0xFF, 0xF6, 0xA1)))
        {
            g.FillPath(bodyBrush, paperPath);
        }

        // Adhesive top strip
        using (var stripBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(0xEF, 0xE3, 0x7D)))
        {
            g.FillRectangle(stripBrush, left, top, size, stripHeight);
        }

        // Paper outline
        using (var outlinePen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(0xB8, 0xA8, 0x45), 1.2f))
        {
            g.DrawPath(outlinePen, paperPath);
        }

        // Folded corner triangle
        var foldPoints = new[]
        {
            new System.Drawing.Point(left + size - fold, top + size),
            new System.Drawing.Point(left + size - fold, top + size - fold),
            new System.Drawing.Point(left + size, top + size - fold),
        };
        using (var foldBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(0xDF, 0xCF, 0x67)))
        {
            g.FillPolygon(foldBrush, foldPoints);
        }
        using (var foldPen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(0xB8, 0xA8, 0x45), 1.0f))
        {
            g.DrawLines(foldPen, foldPoints);
        }

        var hIcon = bmp.GetHicon();
        var icon = System.Drawing.Icon.FromHandle(hIcon);
        return (icon, hIcon);
    }
}
