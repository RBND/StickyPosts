using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using StickyPosts.Models;

namespace StickyPosts.Services;

public sealed record InstallCopyResult(string InstalledExePath, bool ShouldDeleteSource);

public sealed class InstallService
{
    public InstallService(string? installDirectory = null, string? startMenuShortcutPath = null)
    {
        InstallDirectory = string.IsNullOrWhiteSpace(installDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                "StickyPosts")
            : installDirectory;

        InstalledExePath = Path.Combine(InstallDirectory, "StickyPosts.exe");

        StartMenuShortcutPath = string.IsNullOrWhiteSpace(startMenuShortcutPath)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "Microsoft",
                "Windows",
                "Start Menu",
                "Programs",
                "StickyPosts.lnk")
            : startMenuShortcutPath;
    }

    public string InstallDirectory { get; }
    public string InstalledExePath { get; }
    public string StartMenuShortcutPath { get; }

    public bool IsRunningFromInstallDirectory(string? currentExePath = null)
    {
        var candidate = currentExePath ?? Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        return string.Equals(
            Path.GetFullPath(candidate),
            Path.GetFullPath(InstalledExePath),
            StringComparison.OrdinalIgnoreCase);
    }

    public bool ShouldPromptForInstall(AppSettings settings, string? currentExePath = null)
    {
        if (settings.InstallPromptHandled)
        {
            return false;
        }

        var candidate = currentExePath ?? Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(candidate) || !File.Exists(candidate))
        {
            return false;
        }

        return !IsRunningFromInstallDirectory(candidate);
    }

    public InstallCopyResult InstallToAppData(string sourceExePath)
    {
        if (string.IsNullOrWhiteSpace(sourceExePath) || !File.Exists(sourceExePath))
        {
            throw new FileNotFoundException("Source executable not found.", sourceExePath);
        }

        Directory.CreateDirectory(InstallDirectory);
        File.Copy(sourceExePath, InstalledExePath, overwrite: true);

        // If running from a non-single-file build (e.g., dotnet run), copy adjacent runtime files
        // and leave the build output directory intact.
        var sourceDir = Path.GetDirectoryName(sourceExePath) ?? "";
        var baseName = Path.GetFileNameWithoutExtension(sourceExePath);
        var siblingDll = Path.Combine(sourceDir, baseName + ".dll");
        var isSingleFile = !File.Exists(siblingDll);

        if (!isSingleFile)
        {
            foreach (var ext in new[] { ".dll", ".deps.json", ".runtimeconfig.json" })
            {
                var src = Path.Combine(sourceDir, baseName + ext);
                if (File.Exists(src))
                {
                    File.Copy(src, Path.Combine(InstallDirectory, Path.GetFileName(src)), overwrite: true);
                }
            }
        }

        SetStartMenuShortcut(enabled: true, targetExePath: InstalledExePath);
        return new InstallCopyResult(InstalledExePath, ShouldDeleteSource: isSingleFile);
    }

    public bool IsStartMenuShortcutEnabled() => File.Exists(StartMenuShortcutPath);

    public void SetStartMenuShortcut(bool enabled, string? targetExePath = null)
    {
        if (!enabled)
        {
            if (File.Exists(StartMenuShortcutPath))
            {
                File.Delete(StartMenuShortcutPath);
            }
            return;
        }

        var target = !string.IsNullOrWhiteSpace(targetExePath)
            ? targetExePath
            : File.Exists(InstalledExePath)
                ? InstalledExePath
                : Environment.ProcessPath;

        if (string.IsNullOrWhiteSpace(target))
        {
            return;
        }

        var shortcutDir = Path.GetDirectoryName(StartMenuShortcutPath);
        if (!string.IsNullOrWhiteSpace(shortcutDir))
        {
            Directory.CreateDirectory(shortcutDir);
        }

        CreateShortcut(StartMenuShortcutPath, target);
    }

    public void RefreshStartMenuShortcutIfInstalled(string? currentExePath = null)
    {
        if (!IsRunningFromInstallDirectory(currentExePath) || !IsStartMenuShortcutEnabled())
        {
            return;
        }

        SetStartMenuShortcut(enabled: true, targetExePath: InstalledExePath);
    }

    public static async Task TryDeleteMovedSourceAsync(string? sourcePath, string currentExePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return;
        }

        var fullSource = Path.GetFullPath(sourcePath);
        var fullCurrent = Path.GetFullPath(currentExePath);
        if (string.Equals(fullSource, fullCurrent, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        for (var attempt = 0; attempt < 15; attempt++)
        {
            try
            {
                if (!File.Exists(fullSource))
                {
                    return;
                }

                File.Delete(fullSource);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(200).ConfigureAwait(false);
            }
        }
    }

    private static readonly Guid ClsidShellLink = new("00021401-0000-0000-C000-000000000046");

    private static void CreateShortcut(string shortcutPath, string targetExePath)
    {
        var shellLinkType = Type.GetTypeFromCLSID(ClsidShellLink)
            ?? throw new InvalidOperationException("Windows ShellLink COM class is unavailable.");
        var link = (IShellLinkW)(Activator.CreateInstance(shellLinkType)
            ?? throw new InvalidOperationException("Failed to create ShellLink COM instance."));
        try
        {
            link.SetPath(targetExePath);
            var workingDir = Path.GetDirectoryName(targetExePath);
            if (!string.IsNullOrWhiteSpace(workingDir))
            {
                link.SetWorkingDirectory(workingDir);
            }
            link.SetDescription("StickyPosts desktop sticky notes");
            link.SetIconLocation(targetExePath, 0);

            var file = (IPersistFile)link;
            file.Save(shortcutPath, fRemember: true);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cchMaxPath, IntPtr pfd, int fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cchMaxName);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cchMaxPath);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cchMaxPath);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cchIconPath, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, int dwReserved);
        void Resolve(IntPtr hwnd, int fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }
}
