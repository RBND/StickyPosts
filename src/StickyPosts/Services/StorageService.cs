using System.IO;
using System.Text.Json;
using StickyPosts.Models;

namespace StickyPosts.Services;

public enum LoadOutcome
{
    FirstRun,
    Ok,
    RecoveredFromBackup,
    CorruptNoBackup
}

public sealed record LoadResult(NotesDocument Document, LoadOutcome Outcome, string? Message);

public sealed record SettingsLoadResult(AppSettings Settings, LoadOutcome Outcome, string? Message);

public sealed class StorageService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public StorageService(string? directory = null)
    {
        DataDirectory = string.IsNullOrWhiteSpace(directory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "StickyPosts")
            : directory;

        Directory.CreateDirectory(DataDirectory);
        NotesFilePath = Path.Combine(DataDirectory, "notes.json");
        SettingsFilePath = Path.Combine(DataDirectory, "settings.json");
    }

    public string DataDirectory { get; }
    public string NotesFilePath { get; }
    public string SettingsFilePath { get; }

    public LoadResult LoadNotes()
    {
        if (!File.Exists(NotesFilePath))
        {
            return new LoadResult(new NotesDocument(), LoadOutcome.FirstRun, null);
        }

        if (TryDeserializeNotes(NotesFilePath, out var doc))
        {
            NormalizeNotes(doc);
            return new LoadResult(doc, LoadOutcome.Ok, null);
        }

        var corruptPath = MoveToCorruptBackup(NotesFilePath, "notes");
        var backupPath = NotesFilePath + ".bak";

        if (File.Exists(backupPath) && TryDeserializeNotes(backupPath, out var backupDoc))
        {
            NormalizeNotes(backupDoc);
            var msg = $"Saved notes were corrupted and moved to '{Path.GetFileName(corruptPath)}'. Restored from backup.";
            return new LoadResult(backupDoc, LoadOutcome.RecoveredFromBackup, msg);
        }

        var noBackupMsg = $"Saved notes were corrupted and moved to '{Path.GetFileName(corruptPath)}'.";
        return new LoadResult(new NotesDocument(), LoadOutcome.CorruptNoBackup, noBackupMsg);
    }

    public void SaveNotes(NotesDocument document)
    {
        NormalizeNotes(document);
        WriteAtomic(NotesFilePath, document);
    }

    public SettingsLoadResult LoadSettings()
    {
        if (!File.Exists(SettingsFilePath))
        {
            return new SettingsLoadResult(new AppSettings(), LoadOutcome.FirstRun, null);
        }

        if (TryDeserializeSettings(SettingsFilePath, out var settings))
        {
            settings.Normalize();
            return new SettingsLoadResult(settings, LoadOutcome.Ok, null);
        }

        var corruptPath = MoveToCorruptBackup(SettingsFilePath, "settings");
        var backupPath = SettingsFilePath + ".bak";

        if (File.Exists(backupPath) && TryDeserializeSettings(backupPath, out var backupSettings))
        {
            backupSettings.Normalize();
            var msg = $"Settings file was corrupted and moved to '{Path.GetFileName(corruptPath)}'. Restored from backup.";
            return new SettingsLoadResult(backupSettings, LoadOutcome.RecoveredFromBackup, msg);
        }

        var defaults = new AppSettings();
        defaults.Normalize();
        var noBackupMsg = $"Settings file was corrupted and moved to '{Path.GetFileName(corruptPath)}'. Defaults restored.";
        return new SettingsLoadResult(defaults, LoadOutcome.CorruptNoBackup, noBackupMsg);
    }

    public void SaveSettings(AppSettings settings)
    {
        settings.Normalize();
        WriteAtomic(SettingsFilePath, settings);
    }

    private static bool TryDeserializeNotes(string path, out NotesDocument document)
    {
        try
        {
            var json = File.ReadAllText(path);
            var parsed = JsonSerializer.Deserialize<NotesDocument>(json, JsonOptions);
            if (parsed is null || parsed.Notes is null)
            {
                document = new NotesDocument();
                return false;
            }

            document = parsed;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            document = new NotesDocument();
            return false;
        }
    }

    private static bool TryDeserializeSettings(string path, out AppSettings settings)
    {
        try
        {
            var json = File.ReadAllText(path);
            var parsed = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            if (parsed is null)
            {
                settings = new AppSettings();
                return false;
            }

            settings = parsed;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            settings = new AppSettings();
            return false;
        }
    }

    private static void NormalizeNotes(NotesDocument document)
    {
        document.Notes ??= [];
        foreach (var note in document.Notes)
        {
            if (note.Id == Guid.Empty)
            {
                note.Id = Guid.NewGuid();
            }

            note.Text ??= "";
            note.ColorKey = NotePalette.Get(note.ColorKey).Key;
            note.Width = IsFinitePositive(note.Width)
                ? Math.Max(StickyNote.MinWidth, note.Width)
                : StickyNote.DefaultWidth;
            note.Height = IsFinitePositive(note.Height)
                ? Math.Max(StickyNote.MinHeight, note.Height)
                : StickyNote.DefaultHeight;

            if (!double.IsFinite(note.Left))
            {
                note.Left = 0;
            }
            if (!double.IsFinite(note.Top))
            {
                note.Top = 0;
            }
        }
    }

    private static bool IsFinitePositive(double value) => double.IsFinite(value) && value > 0;

    private string MoveToCorruptBackup(string sourcePath, string prefix)
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var candidate = Path.Combine(DataDirectory, $"{prefix}.corrupt-{stamp}.json");
        var suffix = 1;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(DataDirectory, $"{prefix}.corrupt-{stamp}-{suffix}.json");
            suffix++;
        }

        File.Move(sourcePath, candidate);
        return candidate;
    }

    private static void WriteAtomic<T>(string targetPath, T payload)
    {
        var tmpPath = targetPath + ".tmp";
        var backupPath = targetPath + ".bak";

        using (var stream = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, payload, JsonOptions);
            stream.Flush(flushToDisk: true);
        }

        if (File.Exists(targetPath))
        {
            File.Replace(tmpPath, targetPath, backupPath, ignoreMetadataErrors: true);
        }
        else
        {
            File.Move(tmpPath, targetPath);
        }
    }
}
