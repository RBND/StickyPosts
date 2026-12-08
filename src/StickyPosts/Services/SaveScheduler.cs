using System.Windows.Threading;
using StickyPosts.Core;
using StickyPosts.Models;

namespace StickyPosts.Services;

public sealed class SaveScheduler
{
    private readonly StorageService _storage;
    private readonly NoteBook _noteBook;
    private readonly Action<string>? _onSaveError;
    private readonly DispatcherTimer _timer;
    private bool _pending;

    public SaveScheduler(
        StorageService storage,
        NoteBook noteBook,
        Dispatcher dispatcher,
        Action<string>? onSaveError = null)
    {
        _storage = storage;
        _noteBook = noteBook;
        _onSaveError = onSaveError;

        _timer = new DispatcherTimer(DispatcherPriority.Background, dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(600),
        };
        _timer.Tick += (_, _) => FlushNow();
    }

    public void Schedule()
    {
        _pending = true;
        _timer.Stop();
        _timer.Start();
    }

    public void FlushNow()
    {
        _timer.Stop();
        if (!_pending)
        {
            return;
        }

        _pending = false;
        try
        {
            var doc = new NotesDocument
            {
                SchemaVersion = 1,
                Notes = _noteBook.Snapshot(),
            };
            _storage.SaveNotes(doc);
        }
        catch (Exception ex)
        {
            _onSaveError?.Invoke($"Could not save notes: {ex.Message}");
        }
    }
}
