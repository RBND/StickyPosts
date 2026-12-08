using System.IO;
using StickyPosts.Models;
using StickyPosts.Services;

namespace StickyPosts.Tests;

public sealed class InstallServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _installDir;
    private readonly string _shortcutPath;
    private readonly InstallService _service;

    public InstallServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "StickyPostsInstallTests_" + Guid.NewGuid().ToString("N"));
        _installDir = Path.Combine(_tempDir, "AppDataPrograms", "StickyPosts");
        _shortcutPath = Path.Combine(_tempDir, "StartMenu", "StickyPosts.lnk");
        Directory.CreateDirectory(_tempDir);
        _service = new InstallService(_installDir, _shortcutPath);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void ShouldPromptForInstall_RespectsFlagAndLocation()
    {
        var sourceExe = Path.Combine(_tempDir, "Downloads", "StickyPosts.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(sourceExe)!);
        File.WriteAllText(sourceExe, "exe");

        var settings = new AppSettings { InstallPromptHandled = false };
        Assert.True(_service.ShouldPromptForInstall(settings, sourceExe));

        settings.InstallPromptHandled = true;
        Assert.False(_service.ShouldPromptForInstall(settings, sourceExe));

        settings.InstallPromptHandled = false;
        Directory.CreateDirectory(_installDir);
        File.WriteAllText(_service.InstalledExePath, "exe");
        Assert.False(_service.ShouldPromptForInstall(settings, _service.InstalledExePath));
    }

    [Fact]
    public void InstallToAppData_SingleFile_CopiesExeCreatesShortcutAndRequestsSourceDelete()
    {
        var sourceExe = Path.Combine(_tempDir, "StickyPosts.exe");
        File.WriteAllText(sourceExe, "single-file-exe");

        var result = _service.InstallToAppData(sourceExe);

        Assert.Equal(_service.InstalledExePath, result.InstalledExePath);
        Assert.True(result.ShouldDeleteSource);
        Assert.True(File.Exists(_service.InstalledExePath));
        Assert.True(_service.IsStartMenuShortcutEnabled());
        Assert.True(File.Exists(_shortcutPath));

        _service.SetStartMenuShortcut(false);
        Assert.False(_service.IsStartMenuShortcutEnabled());
    }

    [Fact]
    public void InstallToAppData_NonSingleFile_PreservesSource()
    {
        var devDir = Path.Combine(_tempDir, "DevBin");
        Directory.CreateDirectory(devDir);
        var sourceExe = Path.Combine(devDir, "StickyPosts.exe");
        File.WriteAllText(sourceExe, "apphost");
        File.WriteAllText(Path.Combine(devDir, "StickyPosts.dll"), "dll");

        var result = _service.InstallToAppData(sourceExe);

        Assert.False(result.ShouldDeleteSource);
        Assert.True(File.Exists(Path.Combine(_installDir, "StickyPosts.dll")));
    }

    [Fact]
    public async Task TryDeleteMovedSourceAsync_DeletesSourceOnlyWhenDistinct()
    {
        var sourceExe = Path.Combine(_tempDir, "OldStickyPosts.exe");
        File.WriteAllText(sourceExe, "old");

        await InstallService.TryDeleteMovedSourceAsync(sourceExe, sourceExe);
        Assert.True(File.Exists(sourceExe));

        await InstallService.TryDeleteMovedSourceAsync(sourceExe, _service.InstalledExePath);
        Assert.False(File.Exists(sourceExe));
    }
}
