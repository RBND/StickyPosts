using System.IO;
using System.Windows;
using StickyPosts.Models;
using StickyPosts.Services;

namespace StickyPosts.Tests;

public sealed class StorageServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly StorageService _storage;

    public StorageServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "StickyPostsTests_" + Guid.NewGuid().ToString("N"));
        _storage = new StorageService(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void LoadNotes_MissingFile_ReportsFirstRun()
    {
        var result = _storage.LoadNotes();

        Assert.Equal(LoadOutcome.FirstRun, result.Outcome);
        Assert.Empty(result.Document.Notes);
    }

    [Fact]
    public void SaveAndLoadNotes_RoundTrips()
    {
        var doc = new NotesDocument
        {
            Notes =
            [
                new StickyNote
                {
                    Text = "Hello\nWorld",
                    Left = 120,
                    Top = 80,
                    Width = 300,
                    Height = 250,
                    IsPinned = true,
                    IsLocked = true,
                    ColorKey = "pink",
                }
            ]
        };

        _storage.SaveNotes(doc);
        var loaded = _storage.LoadNotes();

        Assert.Equal(LoadOutcome.Ok, loaded.Outcome);
        var note = Assert.Single(loaded.Document.Notes);
        Assert.Equal("Hello\nWorld", note.Text);
        Assert.Equal(120, note.Left);
        Assert.Equal(80, note.Top);
        Assert.Equal(300, note.Width);
        Assert.Equal(250, note.Height);
        Assert.True(note.IsPinned);
        Assert.True(note.IsLocked);
        Assert.Equal("pink", note.ColorKey);
    }

    [Fact]
    public void SaveTwice_CreatesBackupWithPreviousContent()
    {
        var first = new NotesDocument { Notes = [new StickyNote { Text = "Version 1" }] };
        var second = new NotesDocument { Notes = [new StickyNote { Text = "Version 2" }] };

        _storage.SaveNotes(first);
        _storage.SaveNotes(second);

        var bakPath = _storage.NotesFilePath + ".bak";
        Assert.True(File.Exists(bakPath));
        var bakContent = File.ReadAllText(bakPath);
        Assert.Contains("Version 1", bakContent);
        Assert.DoesNotContain("Version 2", bakContent);
    }

    [Fact]
    public void LoadNotes_MalformedWithBackup_MovesCorruptAndRecovers()
    {
        var valid = new NotesDocument { Notes = [new StickyNote { Text = "Backup text" }] };
        _storage.SaveNotes(valid);
        _storage.SaveNotes(new NotesDocument { Notes = [new StickyNote { Text = "Latest text" }] });

        File.WriteAllText(_storage.NotesFilePath, "{garbage");

        var loaded = _storage.LoadNotes();

        Assert.Equal(LoadOutcome.RecoveredFromBackup, loaded.Outcome);
        Assert.NotNull(loaded.Message);
        var note = Assert.Single(loaded.Document.Notes);
        Assert.Equal("Backup text", note.Text);

        var corruptFiles = Directory.GetFiles(_tempDir, "notes.corrupt-*.json");
        var corruptFile = Assert.Single(corruptFiles);
        Assert.Equal("{garbage", File.ReadAllText(corruptFile));
    }

    [Fact]
    public void LoadNotes_MalformedWithoutBackup_MovesCorruptAndReturnsCorruptNoBackup()
    {
        File.WriteAllText(_storage.NotesFilePath, "{broken");

        var loaded = _storage.LoadNotes();

        Assert.Equal(LoadOutcome.CorruptNoBackup, loaded.Outcome);
        Assert.Empty(loaded.Document.Notes);
        Assert.Single(Directory.GetFiles(_tempDir, "notes.corrupt-*.json"));
    }

    [Fact]
    public void SaveAndLoadSettings_RoundTripsAndClampsOpacityAndFixesInvalidHotkeys()
    {
        var settings = new AppSettings
        {
            IdleTransparencyEnabled = false,
            IdleOpacity = 5.0,
            NewNoteGlobalHotkey = "Ctrl+Alt+M",
            DuplicateNoteShortcut = "Ctrl+D",
            PinNoteShortcut = "Ctrl+P",
            DeleteNoteShortcut = "Ctrl+Shift+Delete",
        };
        Assert.Equal(AppSettings.MaxIdleOpacity, settings.IdleOpacity);

        settings.IdleOpacity = -1.0;
        Assert.Equal(AppSettings.MinIdleOpacity, settings.IdleOpacity);

        _storage.SaveSettings(settings);
        var loaded = _storage.LoadSettings();
        Assert.Equal(LoadOutcome.Ok, loaded.Outcome);
        Assert.False(loaded.Settings.IdleTransparencyEnabled);
        Assert.Equal(AppSettings.MinIdleOpacity, loaded.Settings.IdleOpacity);
        Assert.Equal("Ctrl+Alt+M", loaded.Settings.NewNoteGlobalHotkey);

        // Write invalid hotkey strings & out-of-range opacity directly to JSON.
        File.WriteAllText(_storage.SettingsFilePath, """
        {
          "schemaVersion": 1,
          "idleTransparencyEnabled": true,
          "idleOpacity": 5.0,
          "newNoteGlobalHotkey": "Shift+A",
          "duplicateNoteShortcut": "Ctrl+C",
          "pinNoteShortcut": "Ctrl+P",
          "deleteNoteShortcut": "Ctrl+Delete"
        }
        """);

        var sanitized = _storage.LoadSettings();
        Assert.Equal(0.95, sanitized.Settings.IdleOpacity);
        Assert.Equal(AppSettings.DefaultNewNoteGlobalHotkey, sanitized.Settings.NewNoteGlobalHotkey);
        Assert.Equal(AppSettings.DefaultDuplicateNoteShortcut, sanitized.Settings.DuplicateNoteShortcut);
        Assert.Equal("Ctrl+P", sanitized.Settings.PinNoteShortcut);
        Assert.Equal(AppSettings.DefaultDeleteNoteShortcut, sanitized.Settings.DeleteNoteShortcut);
    }
}
