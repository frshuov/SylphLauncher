using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop.ViewModels;

public partial class MainViewModel
{
    private LocalContent[] _allFiles = [];
    private LocalContent[] _allScreenshots = [];

    [ObservableProperty] public partial string FileSearch { get; set; } = "";
    [ObservableProperty] public partial LocalContent[] Files { get; private set; } = [];
    [ObservableProperty] public partial LocalContent[] Screenshots { get; private set; } = [];

    partial void OnFileSearchChanged(string value) =>
        Files = _allFiles.Where(item => item.Name.Contains(value.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();

    partial void OnPageChanged(int value)
    {
        if (value == Pages.Files) ListFiles();
        if (value == Pages.Screenshots) ListScreenshots();
    }

    [RelayCommand]
    private void ListFiles()
    {
        try
        {
            var root = WorkingDirectory;
            if (!Directory.Exists(root))
            {
                _allFiles = Files = [];
                return;
            }

            var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                { "assets", "libraries", "runtime", "versions", "natives", "backups" };
            _allFiles = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => excluded.Contains(part)))
                .Take(5000)
                .Select(path => new FileInfo(path))
                .Select(file => new LocalContent(Path.GetRelativePath(root, file.FullName), file.FullName,
                    file.Length, file.LastWriteTime))
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            Files = _allFiles.Where(item => item.Name.Contains(FileSearch.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
        }
        catch (Exception ex)
        {
            Files = [];
            Status = ErrorMessages.For(ex);
        }
    }

    [RelayCommand]
    private void ListScreenshots()
    {
        try
        {
            _allScreenshots = Settings.Installations.SelectMany(instance =>
            {
                var directory = Path.Combine(Settings.GetGameDirectory(instance), "screenshots");
                return Directory.Exists(directory)
                    ? Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly)
                        .Where(path => new[] { ".png", ".jpg", ".jpeg" }.Contains(Path.GetExtension(path),
                            StringComparer.OrdinalIgnoreCase))
                        .Select(path => new FileInfo(path))
                        .Select(file => new LocalContent(file.Name, file.FullName, file.Length, file.LastWriteTime,
                            instance.Name))
                    : [];
            }).OrderByDescending(item => item.LastModified).ToArray();
            Screenshots = _allScreenshots;
        }
        catch (Exception ex)
        {
            Screenshots = [];
            Status = ErrorMessages.For(ex);
        }
    }

    public void OpenContent(LocalContent content)
    {
        try
        {
            Process.Start(new ProcessStartInfo(content.FullPath) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) { Status = ErrorMessages.For(ex); }
    }
}
