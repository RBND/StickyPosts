using System.ComponentModel;
using System.Windows;
using StickyPosts.Core;
using StickyPosts.Models;
using StickyPosts.Services;

namespace StickyPosts.Views;

public partial class SettingsWindow : Window
{
    private readonly AppSettings _original;
    private readonly NoteWindowCoordinator _coordinator;
    private readonly GlobalHotkeyService _hotkeyService;
    private readonly StartupService _startupService;
    private readonly InstallService _installService;
    private readonly Action<AppSettings> _onSettingsSaved;
    private readonly bool _initializing;
    private bool _saved;

    public SettingsWindow(
        AppSettings currentSettings,
        NoteWindowCoordinator coordinator,
        GlobalHotkeyService hotkeyService,
        StartupService startupService,
        InstallService installService,
        Action<AppSettings> onSettingsSaved)
    {
        _original = currentSettings.Clone();
        _coordinator = coordinator;
        _hotkeyService = hotkeyService;
        _startupService = startupService;
        _installService = installService;
        _onSettingsSaved = onSettingsSaved;

        _initializing = true;
        InitializeComponent();

        FadeEnabledCheckBox.IsChecked = _original.IdleTransparencyEnabled;
        OpacitySlider.Value = Math.Round(_original.IdleOpacity * 100.0);
        OpacitySlider.IsEnabled = _original.IdleTransparencyEnabled;
        UpdateOpacityLabel();

        NewNoteBox.Shortcut = _original.NewNoteGlobalHotkey;
        DuplicateBox.Shortcut = _original.DuplicateNoteShortcut;
        PinBox.Shortcut = _original.PinNoteShortcut;
        DeleteBox.Shortcut = _original.DeleteNoteShortcut;

        WireCaptureBox(NewNoteBox);
        WireCaptureBox(DuplicateBox);
        WireCaptureBox(PinBox);
        WireCaptureBox(DeleteBox);

        StartupCheckBox.IsChecked = _startupService.IsEnabled();
        StartMenuCheckBox.IsChecked = _installService.IsStartMenuShortcutEnabled();
        _initializing = false;
    }

    private void WireCaptureBox(HotkeyCaptureBox box)
    {
        box.SuspendGlobalHotkey = _hotkeyService.Suspend;
        box.ResumeGlobalHotkey = _hotkeyService.Resume;
        box.ErrorOccurred = ShowError;
    }

    private void ShowError(string? message)
    {
        ErrorTextBlock.Text = message ?? "";
    }

    private void UpdateOpacityLabel()
    {
        OpacityValueLabel.Text = $"{(int)Math.Round(OpacitySlider.Value)}%";
    }

    private void PushLivePreview()
    {
        if (_initializing)
        {
            return;
        }

        var preview = _original.Clone();
        preview.IdleTransparencyEnabled = FadeEnabledCheckBox.IsChecked == true;
        preview.IdleOpacity = OpacitySlider.Value / 100.0;
        _coordinator.ApplySettings(preview);
    }

    private void OnTransparencySettingChanged(object sender, RoutedEventArgs e)
    {
        if (_initializing)
        {
            return;
        }

        OpacitySlider.IsEnabled = FadeEnabledCheckBox.IsChecked == true;
        PushLivePreview();
    }

    private void OnOpacitySliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_initializing)
        {
            return;
        }

        UpdateOpacityLabel();
        PushLivePreview();
    }

    private void OnResetDefaultsClick(object sender, RoutedEventArgs e)
    {
        NewNoteBox.Shortcut = AppSettings.DefaultNewNoteGlobalHotkey;
        DuplicateBox.Shortcut = AppSettings.DefaultDuplicateNoteShortcut;
        PinBox.Shortcut = AppSettings.DefaultPinNoteShortcut;
        DeleteBox.Shortcut = AppSettings.DefaultDeleteNoteShortcut;
        ShowError(null);
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var candidate = new AppSettings
        {
            SchemaVersion = _original.SchemaVersion,
            IdleTransparencyEnabled = FadeEnabledCheckBox.IsChecked == true,
            IdleOpacity = OpacitySlider.Value / 100.0,
            NewNoteGlobalHotkey = NewNoteBox.Shortcut,
            DuplicateNoteShortcut = DuplicateBox.Shortcut,
            PinNoteShortcut = PinBox.Shortcut,
            DeleteNoteShortcut = DeleteBox.Shortcut,
            InstallPromptHandled = _original.InstallPromptHandled,
        };

        if (HotkeyParser.HasConflicts(candidate, out var conflictMessage))
        {
            ShowError(conflictMessage);
            return;
        }

        if (!string.Equals(candidate.NewNoteGlobalHotkey, _original.NewNoteGlobalHotkey, StringComparison.OrdinalIgnoreCase))
        {
            _hotkeyService.Resume();
            var newHotkey = HotkeyParser.Parse(candidate.NewNoteGlobalHotkey);
            if (!_hotkeyService.TryRegister(newHotkey, out var regError))
            {
                ShowError(regError);
                if (HotkeyParser.TryParse(_original.NewNoteGlobalHotkey, out var oldHotkey))
                {
                    _hotkeyService.TryRegister(oldHotkey, out _);
                }
                return;
            }
        }

        _onSettingsSaved(candidate);
        _coordinator.ApplySettings(candidate);
        _startupService.SetEnabled(StartupCheckBox.IsChecked == true);
        _installService.SetStartMenuShortcut(StartMenuCheckBox.IsChecked == true);

        _saved = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        _hotkeyService.Resume();
        if (!_saved)
        {
            _coordinator.ApplySettings(_original);
        }
    }
}
