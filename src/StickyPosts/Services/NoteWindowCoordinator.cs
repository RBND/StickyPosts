using System.Media;
using System.Windows;
using StickyPosts.Core;
using StickyPosts.Models;
using StickyPosts.Views;

namespace StickyPosts.Services;

public sealed class NoteWindowCoordinator
{
    private readonly NoteBook _noteBook;
    private readonly SaveScheduler _saveScheduler;
    private readonly Dictionary<Guid, NoteWindow> _windows = [];
    private AppSettings _settings;
    private Rect? _lastCreatedBounds;

    public NoteWindowCoordinator(
        NoteBook noteBook,
        SaveScheduler saveScheduler,
        AppSettings settings)
    {
        _noteBook = noteBook;
        _saveScheduler = saveScheduler;
        _settings = settings;
    }

    public bool AreNotesHidden { get; private set; }

    public event Action? NotesVisibilityChanged;
    public event Action? OpenSettingsRequested;

    public void OpenAllNotes()
    {
        foreach (var note in _noteBook.Notes)
        {
            OpenWindowFor(note, activate: false);
        }
    }

    public NoteWindow CreateNote()
    {
        if (AreNotesHidden)
        {
            ShowAll();
        }

        var primaryWorkArea = SystemParameters.WorkArea;
        var noteSize = new Size(StickyNote.DefaultWidth, StickyNote.DefaultHeight);
        var pos = PlacementHelper.NextCascadePosition(_lastCreatedBounds, primaryWorkArea, noteSize);

        var note = _noteBook.Create(pos, noteSize);
        _lastCreatedBounds = new Rect(note.Left, note.Top, note.Width, note.Height);
        _saveScheduler.Schedule();

        var window = OpenWindowFor(note, activate: true);
        window.FocusEditor();
        return window;
    }

    public NoteWindow? Duplicate(NoteWindow sourceWindow)
    {
        var source = _noteBook.Notes.FirstOrDefault(n => n.Id == sourceWindow.NoteId);
        if (source is null)
        {
            return null;
        }

        var workAreas = GetAllWorkAreasInDips(sourceWindow);
        var copy = _noteBook.Duplicate(source, workAreas);
        _lastCreatedBounds = new Rect(copy.Left, copy.Top, copy.Width, copy.Height);
        _saveScheduler.Schedule();

        var window = OpenWindowFor(copy, activate: true);
        window.FocusEditor();
        return window;
    }

    public void RequestDelete(NoteWindow window)
    {
        var note = _noteBook.Notes.FirstOrDefault(n => n.Id == window.NoteId);
        if (note is null)
        {
            return;
        }

        var decision = _noteBook.EvaluateDelete(note);
        switch (decision)
        {
            case DeleteDecision.Blocked:
                SystemSounds.Beep.Play();
                return;

            case DeleteDecision.DeleteNow:
                CloseAndRemove(window, note.Id);
                return;

            case DeleteDecision.NeedsConfirmation:
                window.SetModalOpen(true);
                try
                {
                    var result = MessageBox.Show(
                        window,
                        "Delete this note? This can't be undone.",
                        "StickyPosts",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning,
                        MessageBoxResult.No);

                    if (result == MessageBoxResult.Yes)
                    {
                        CloseAndRemove(window, note.Id);
                    }
                }
                finally
                {
                    window.SetModalOpen(false);
                }
                return;
        }
    }

    public void UpdateText(NoteWindow window, string text)
    {
        _noteBook.UpdateText(window.NoteId, text);
        _saveScheduler.Schedule();
    }

    public void UpdateBounds(NoteWindow window, double left, double top, double width, double height)
    {
        _noteBook.UpdateBounds(window.NoteId, left, top, width, height);
        _saveScheduler.Schedule();
    }

    public void SetPinned(NoteWindow window, bool pinned)
    {
        _noteBook.SetPinned(window.NoteId, pinned);
        _saveScheduler.Schedule();
    }

    public void SetLocked(NoteWindow window, bool locked)
    {
        _noteBook.SetLocked(window.NoteId, locked);
        _saveScheduler.Schedule();
    }

    public void SetColor(NoteWindow window, string colorKey)
    {
        _noteBook.SetColor(window.NoteId, colorKey);
        _saveScheduler.Schedule();
    }

    public void ShowAll()
    {
        AreNotesHidden = false;
        foreach (var window in _windows.Values)
        {
            window.Show();
        }
        NotesVisibilityChanged?.Invoke();
    }

    public void HideAll()
    {
        AreNotesHidden = true;
        foreach (var window in _windows.Values)
        {
            window.Hide();
        }
        NotesVisibilityChanged?.Invoke();
    }

    public void ToggleShowHideAll()
    {
        if (AreNotesHidden)
        {
            ShowAll();
        }
        else
        {
            HideAll();
        }
    }

    public void ApplySettings(AppSettings settings)
    {
        _settings = settings;
        foreach (var window in _windows.Values)
        {
            window.ApplySettings(settings);
        }
    }

    public void RequestOpenSettings()
    {
        OpenSettingsRequested?.Invoke();
    }

    private NoteWindow OpenWindowFor(StickyNote note, bool activate)
    {
        if (_windows.TryGetValue(note.Id, out var existing))
        {
            if (activate)
            {
                existing.Show();
                existing.Activate();
            }
            return existing;
        }

        var window = new NoteWindow(note, _settings, this);
        _windows[note.Id] = window;
        window.Closed += (_, _) => _windows.Remove(note.Id);

        if (!AreNotesHidden)
        {
            window.Show();
            if (activate)
            {
                window.Activate();
            }
        }

        return window;
    }

    private void CloseAndRemove(NoteWindow window, Guid noteId)
    {
        _windows.Remove(noteId);
        _noteBook.Remove(noteId);
        _saveScheduler.Schedule();
        window.Close();
    }

    private static Rect[] GetAllWorkAreasInDips(System.Windows.Media.Visual referenceVisual)
    {
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(referenceVisual);
        var scaleX = dpi.DpiScaleX <= 0 ? 1.0 : dpi.DpiScaleX;
        var scaleY = dpi.DpiScaleY <= 0 ? 1.0 : dpi.DpiScaleY;

        return System.Windows.Forms.Screen.AllScreens
            .Select(s => new Rect(
                s.WorkingArea.X / scaleX,
                s.WorkingArea.Y / scaleY,
                s.WorkingArea.Width / scaleX,
                s.WorkingArea.Height / scaleY))
            .ToArray();
    }
}
