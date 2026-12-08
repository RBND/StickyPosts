using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using StickyPosts.Core;
using StickyPosts.Models;
using StickyPosts.Services;
using StickyPosts.Views;

namespace StickyPosts;

public partial class App : Application
{
    private const string MutexName = @"Local\StickyPosts_SingleInstance";
    private const string NewNoteEventName = @"Local\StickyPosts_NewNote";

    private static Mutex? _instanceMutex;
    private static EventWaitHandle? _newNoteEvent;
    private static bool _ownsMutex;

    private RegisteredWaitHandle? _waitHandle;
    private StorageService? _storage;
    private AppSettings _settings = new();
    private NoteBook? _noteBook;
    private SaveScheduler? _saveScheduler;
    private NoteWindowCoordinator? _coordinator;
    private GlobalHotkeyService? _hotkeyService;
    private StartupService? _startupService;
    private InstallService? _installService;
    private TrayIconService? _trayService;
    private SettingsWindow? _settingsWindow;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        SessionEnding += OnSessionEnding;

        // 1. Single-instance check
        _instanceMutex = new Mutex(initiallyOwned: true, name: MutexName, out var createdNew);
        _ownsMutex = createdNew;
        _newNoteEvent = new EventWaitHandle(initialState: false, EventResetMode.AutoReset, name: NewNoteEventName);

        if (!createdNew)
        {
            NativeMethods.AllowSetForegroundWindow(NativeMethods.AsfwAny);
            _newNoteEvent.Set();
            Shutdown();
            return;
        }

        _waitHandle = ThreadPool.RegisterWaitForSingleObject(
            _newNoteEvent,
            (_, _) => Dispatcher.BeginInvoke(() => _coordinator?.CreateNote()),
            state: null,
            millisecondsTimeOutInterval: Timeout.Infinite,
            executeOnlyOnce: false);

        // 2. StorageService
        _storage = new StorageService();

        // 3. Load settings
        var settingsResult = _storage.LoadSettings();
        _settings = settingsResult.Settings;

        // 3a. Clean up moved source exe if relaunched after installing to AppData
        var movedSource = GetInstalledFromArg(e.Args);
        if (!string.IsNullOrWhiteSpace(movedSource) && !string.IsNullOrWhiteSpace(Environment.ProcessPath))
        {
            _ = InstallService.TryDeleteMovedSourceAsync(movedSource, Environment.ProcessPath);
        }

        // 3b. First-launch Install vs. Portable prompt
        _installService = new InstallService();
        if (_installService.ShouldPromptForInstall(_settings))
        {
            var prompt = new InstallPromptWindow();
            var wantsInstall = prompt.ShowDialog() == true;

            _settings.InstallPromptHandled = true;
            try
            {
                _storage.SaveSettings(_settings);
            }
            catch
            {
                // Best-effort settings save before relaunch.
            }

            if (wantsInstall && !string.IsNullOrWhiteSpace(Environment.ProcessPath))
            {
                try
                {
                    var currentExe = Environment.ProcessPath;
                    var installResult = _installService.InstallToAppData(currentExe);
                    CleanupResources();

                    var psi = new ProcessStartInfo(installResult.InstalledExePath)
                    {
                        UseShellExecute = true,
                    };
                    if (installResult.ShouldDeleteSource)
                    {
                        psi.ArgumentList.Add("--installed-from");
                        psi.ArgumentList.Add(currentExe);
                    }

                    Process.Start(psi);
                    Shutdown();
                    return;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        $"Could not install StickyPosts to AppData. Continuing in portable mode.\n\n{ex.Message}",
                        "StickyPosts Setup",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }
        }

        // 4. Load notes
        var notesResult = _storage.LoadNotes();

        // 5. NoteBook, SaveScheduler, NoteWindowCoordinator
        _noteBook = new NoteBook(notesResult.Document.Notes);
        _saveScheduler = new SaveScheduler(
            _storage,
            _noteBook,
            Dispatcher,
            errorMsg => _trayService?.ShowBalloon("StickyPosts Save Error", errorMsg));
        _coordinator = new NoteWindowCoordinator(_noteBook, _saveScheduler, _settings);
        _coordinator.OpenSettingsRequested += OpenSettingsWindow;

        // 6. Open a window for every note
        _coordinator.OpenAllNotes();

        // 7. Create one yellow note only on FirstRun
        if (notesResult.Outcome == LoadOutcome.FirstRun)
        {
            _coordinator.CreateNote();
        }

        // 8. TrayIconService
        _trayService = new TrayIconService(
            Dispatcher,
            _coordinator,
            OpenSettingsWindow,
            ExitApplication);

        // 9. Register global hotkey
        _hotkeyService = new GlobalHotkeyService(() => _coordinator.CreateNote());
        if (HotkeyParser.TryParse(_settings.NewNoteGlobalHotkey, out var globalHk))
        {
            if (!_hotkeyService.TryRegister(globalHk, out var regError))
            {
                _trayService.ShowBalloon(
                    "Global Shortcut Unavailable",
                    $"{regError} Change it in Settings.");
            }
        }

        // 10. Refresh startup path and Start Menu shortcut if enabled
        _startupService = new StartupService();
        _startupService.RefreshPathIfEnabled();
        _installService.RefreshStartMenuShortcutIfInstalled();

        // 11. Notify if notes or settings were recovered/corrupt
        if (notesResult.Outcome is LoadOutcome.RecoveredFromBackup or LoadOutcome.CorruptNoBackup &&
            !string.IsNullOrWhiteSpace(notesResult.Message))
        {
            _trayService.ShowBalloon("StickyPosts Data Recovery", notesResult.Message);
        }

        if (settingsResult.Outcome is LoadOutcome.RecoveredFromBackup or LoadOutcome.CorruptNoBackup &&
            !string.IsNullOrWhiteSpace(settingsResult.Message))
        {
            _trayService.ShowBalloon("StickyPosts Settings Recovery", settingsResult.Message);
        }
    }

    private void OpenSettingsWindow()
    {
        if (_coordinator is null || _hotkeyService is null || _startupService is null || _installService is null || _storage is null)
        {
            return;
        }

        if (_settingsWindow is not null)
        {
            if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = WindowState.Normal;
            }
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(
            _settings,
            _coordinator,
            _hotkeyService,
            _startupService,
            _installService,
            saved =>
            {
                _settings = saved;
                try
                {
                    _storage.SaveSettings(saved);
                }
                catch (Exception ex)
                {
                    _trayService?.ShowBalloon("StickyPosts Settings Error", $"Could not save settings: {ex.Message}");
                }
            });

        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void OnSessionEnding(object? sender, SessionEndingCancelEventArgs e)
    {
        _saveScheduler?.FlushNow();
    }

    private void ExitApplication()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        _saveScheduler?.FlushNow();
        CleanupResources();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _saveScheduler?.FlushNow();
        CleanupResources();
        base.OnExit(e);
    }

    private void CleanupResources()
    {
        _waitHandle?.Unregister(null);
        _waitHandle = null;

        _hotkeyService?.Dispose();
        _hotkeyService = null;

        _trayService?.Dispose();
        _trayService = null;

        _newNoteEvent?.Dispose();
        _newNoteEvent = null;

        if (_instanceMutex is not null)
        {
            if (_ownsMutex)
            {
                try
                {
                    _instanceMutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                    // Mutex was already released or not owned on this thread.
                }
                _ownsMutex = false;
            }
            _instanceMutex.Dispose();
            _instanceMutex = null;
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            _saveScheduler?.FlushNow();
        }
        catch
        {
            // Best-effort flush before exit.
        }

        try
        {
            var dir = _storage?.DataDirectory ??
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StickyPosts");
            Directory.CreateDirectory(dir);
            var logPath = Path.Combine(dir, "error.log");
            var entry = $"[{DateTimeOffset.Now:O}] {e.Exception}{Environment.NewLine}{Environment.NewLine}";
            File.AppendAllText(logPath, entry);
        }
        catch
        {
            // Best-effort logging.
        }

        MessageBox.Show(
            $"StickyPosts ran into an unexpected error and needs to close.\n\n{e.Exception.Message}",
            "StickyPosts Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private static string? GetInstalledFromArg(string[] args)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--installed-from", StringComparison.Ordinal))
            {
                return args[i + 1];
            }
        }

        return null;
    }
}
