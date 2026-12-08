using System.Windows;
using StickyPosts.Models;

namespace StickyPosts.Core;

public enum DeleteDecision
{
    Blocked,
    DeleteNow,
    NeedsConfirmation
}

public sealed class NoteBook
{
    public const double DuplicateOffset = 24.0;

    private readonly List<StickyNote> _notes = [];

    public NoteBook(IEnumerable<StickyNote>? initialNotes = null)
    {
        if (initialNotes is not null)
        {
            _notes.AddRange(initialNotes);
        }
    }

    public IReadOnlyList<StickyNote> Notes => _notes;

    public event Action? Changed;

    public StickyNote Create(Point position, Size? size = null)
    {
        var targetSize = size ?? new Size(StickyNote.DefaultWidth, StickyNote.DefaultHeight);
        var now = DateTimeOffset.Now;
        var note = new StickyNote
        {
            Id = Guid.NewGuid(),
            Text = "",
            Left = position.X,
            Top = position.Y,
            Width = Math.Max(StickyNote.MinWidth, targetSize.Width),
            Height = Math.Max(StickyNote.MinHeight, targetSize.Height),
            IsPinned = false,
            IsLocked = false,
            ColorKey = NotePalette.Default.Key,
            CreatedAt = now,
            UpdatedAt = now,
        };

        _notes.Add(note);
        Changed?.Invoke();
        return note;
    }

    public StickyNote Duplicate(StickyNote source, IReadOnlyList<Rect> workAreas)
    {
        var width = Math.Max(StickyNote.MinWidth, source.Width);
        var height = Math.Max(StickyNote.MinHeight, source.Height);
        var proposed = new Rect(source.Left + DuplicateOffset, source.Top + DuplicateOffset, width, height);
        var visible = PlacementHelper.EnsureVisible(proposed, workAreas, StickyNote.StripHeight);

        var now = DateTimeOffset.Now;
        var copy = new StickyNote
        {
            Id = Guid.NewGuid(),
            Text = source.Text,
            Left = visible.Left,
            Top = visible.Top,
            Width = visible.Width,
            Height = visible.Height,
            IsPinned = source.IsPinned,
            IsLocked = false,
            ColorKey = NotePalette.Get(source.ColorKey).Key,
            CreatedAt = now,
            UpdatedAt = now,
        };

        _notes.Add(copy);
        Changed?.Invoke();
        return copy;
    }

    public DeleteDecision EvaluateDelete(StickyNote note)
    {
        if (note.IsLocked)
        {
            return DeleteDecision.Blocked;
        }

        return string.IsNullOrWhiteSpace(note.Text)
            ? DeleteDecision.DeleteNow
            : DeleteDecision.NeedsConfirmation;
    }

    public bool Remove(Guid id)
    {
        var index = _notes.FindIndex(n => n.Id == id);
        if (index < 0)
        {
            return false;
        }

        if (_notes[index].IsLocked)
        {
            return false;
        }

        _notes.RemoveAt(index);
        Changed?.Invoke();
        return true;
    }

    public void UpdateText(Guid id, string text)
    {
        var note = Find(id);
        if (note is null || note.IsLocked || string.Equals(note.Text, text, StringComparison.Ordinal))
        {
            return;
        }

        note.Text = text;
        note.UpdatedAt = DateTimeOffset.Now;
        Changed?.Invoke();
    }

    public void UpdateBounds(Guid id, double left, double top, double width, double height)
    {
        var note = Find(id);
        if (note is null || note.IsLocked)
        {
            return;
        }

        var clampedWidth = Math.Max(StickyNote.MinWidth, width);
        var clampedHeight = Math.Max(StickyNote.MinHeight, height);

        note.Left = left;
        note.Top = top;
        note.Width = clampedWidth;
        note.Height = clampedHeight;
        note.UpdatedAt = DateTimeOffset.Now;
        Changed?.Invoke();
    }

    public void SetPinned(Guid id, bool pinned)
    {
        var note = Find(id);
        if (note is null || note.IsPinned == pinned)
        {
            return;
        }

        note.IsPinned = pinned;
        note.UpdatedAt = DateTimeOffset.Now;
        Changed?.Invoke();
    }

    public void SetLocked(Guid id, bool locked)
    {
        var note = Find(id);
        if (note is null || note.IsLocked == locked)
        {
            return;
        }

        note.IsLocked = locked;
        note.UpdatedAt = DateTimeOffset.Now;
        Changed?.Invoke();
    }

    public void SetColor(Guid id, string colorKey)
    {
        var note = Find(id);
        if (note is null)
        {
            return;
        }

        var normalized = NotePalette.Get(colorKey).Key;
        if (string.Equals(note.ColorKey, normalized, StringComparison.Ordinal))
        {
            return;
        }

        note.ColorKey = normalized;
        note.UpdatedAt = DateTimeOffset.Now;
        Changed?.Invoke();
    }

    public List<StickyNote> Snapshot() =>
    [
        .. _notes.Select(n => new StickyNote
        {
            Id = n.Id,
            Text = n.Text,
            Left = n.Left,
            Top = n.Top,
            Width = n.Width,
            Height = n.Height,
            IsPinned = n.IsPinned,
            IsLocked = n.IsLocked,
            ColorKey = n.ColorKey,
            CreatedAt = n.CreatedAt,
            UpdatedAt = n.UpdatedAt,
        })
    ];

    private StickyNote? Find(Guid id) => _notes.FirstOrDefault(n => n.Id == id);
}
