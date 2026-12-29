using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using YtMp4.Services;

namespace YtMp4.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly DownloadService _service = new();
    private CancellationTokenSource? _cts;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DownloadCommand))]
    private string _url = string.Empty;

    [ObservableProperty] private string _outputFolder =
        Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);

    /// <summary>
    /// Constrains the download to H.264 + AAC (and converts if YouTube has no H.264 ladder),
    /// which is all X.com accepts. Uncheck it to get the best available stream instead — that
    /// can be AV1 or VP9, and can go above 1080p.
    /// </summary>
    [ObservableProperty] private bool _isXCompatible = true;

    [ObservableProperty] private double _progressValue;
    [ObservableProperty] private string _statusText = "Ready";
    [ObservableProperty] private string _speedText = string.Empty;
    [ObservableProperty] private bool _isDownloading;
    [ObservableProperty] private bool _isIndeterminate;

    /// <summary>Shown when a failure looks like Microsoft Defender removed or blocked the tools.</summary>
    [ObservableProperty] private bool _showDefenderFix;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayVideoCommand))]
    [NotifyPropertyChangedFor(nameof(HasCompletedDownload))]
    private string? _lastDownloadedFile;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenLogCommand))]
    [NotifyPropertyChangedFor(nameof(HasLogFile))]
    private string? _lastLogFilePath;

    public bool HasCompletedDownload => !string.IsNullOrEmpty(LastDownloadedFile);
    public bool HasLogFile => !string.IsNullOrEmpty(LastLogFilePath);

    [RelayCommand(CanExecute = nameof(CanDownload))]
    private async Task DownloadAsync()
    {
        _cts = new CancellationTokenSource();
        IsDownloading = true;
        ProgressValue = 0;
        SpeedText = string.Empty;
        StatusText = "Starting...";
        IsIndeterminate = true;
        LastDownloadedFile = null;

        var progress = new Progress<DownloadProgress>(update =>
        {
            if (update.IsMerging)
            {
                IsIndeterminate = true;
                StatusText = "Merging streams...";
                return;
            }

            if (update.IsTranscoding)
            {
                IsIndeterminate = false;
                ProgressValue = update.Percentage;
                SpeedText = string.Empty;
                StatusText = update.Status;
                return;
            }

            if (update.IsInfoOnly)
            {
                IsIndeterminate = true;
                StatusText = update.Status;
                return;
            }

            IsIndeterminate = false;
            ProgressValue = update.Percentage;
            bool finishing = update.Percentage >= 100;
            SpeedText = finishing ? string.Empty : update.Speed;
            StatusText = finishing ? "Finishing..." : "Downloading...";
        });

        try
        {
            var path = await _service.DownloadAsync(Url, OutputFolder, IsXCompatible, progress, _cts.Token);
            IsIndeterminate = false;
            ProgressValue = 100;
            LastDownloadedFile = path;
            StatusText = "Done!";
        }
        catch (OperationCanceledException)
        {
            IsIndeterminate = false;
            ProgressValue = 0;
            StatusText = "Cancelled.";
        }
        catch (Exception ex)
        {
            IsIndeterminate = false;
            if (_service.LooksLikeAntivirusBlock(ex))
            {
                ShowDefenderFix = true;
                StatusText = "Windows Defender appears to be blocking YtMp4's tools.";
            }
            else
            {
                StatusText = $"Error: {ex.Message}";
            }
        }
        finally
        {
            IsDownloading = false;
            SpeedText = string.Empty;
            LastLogFilePath = _service.LastLogFilePath;
            _cts.Dispose();
            _cts = null;
        }
    }

    [RelayCommand(CanExecute = nameof(CanOpenLog))]
    private void OpenLog()
    {
        if (string.IsNullOrEmpty(LastLogFilePath) || !File.Exists(LastLogFilePath)) return;
        Process.Start(new ProcessStartInfo(LastLogFilePath) { UseShellExecute = true });
    }

    private bool CanOpenLog() => !string.IsNullOrEmpty(LastLogFilePath) && File.Exists(LastLogFilePath);

    private bool CanDownload() => !string.IsNullOrWhiteSpace(Url);

    [RelayCommand]
    private void Cancel()
    {
        _cts?.Cancel();
    }

    [RelayCommand]
    private void BrowseFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select download folder",
            InitialDirectory = OutputFolder
        };
        if (dialog.ShowDialog() == true)
            OutputFolder = dialog.FolderName;
    }

    [RelayCommand]
    private void OpenFolder()
    {
        if (!Directory.Exists(OutputFolder)) return;
        // If we have a specific file, select it in Explorer; otherwise just open the folder.
        if (!string.IsNullOrEmpty(LastDownloadedFile) && File.Exists(LastDownloadedFile))
            Process.Start("explorer.exe", $"/select,\"{LastDownloadedFile}\"");
        else
            Process.Start("explorer.exe", $"\"{OutputFolder}\"");
    }

    [RelayCommand(CanExecute = nameof(CanPlayVideo))]
    private void PlayVideo()
    {
        if (string.IsNullOrEmpty(LastDownloadedFile) || !File.Exists(LastDownloadedFile)) return;
        Process.Start(new ProcessStartInfo(LastDownloadedFile) { UseShellExecute = true });
    }

    private bool CanPlayVideo() => !string.IsNullOrEmpty(LastDownloadedFile) && File.Exists(LastDownloadedFile);

    /// <summary>
    /// Opt-in fallback for zip users: adds a Defender exclusion for the app and its tools
    /// folder. Triggers a single UAC prompt; never runs without the user clicking it.
    /// </summary>
    [RelayCommand]
    private void FixDefender()
    {
        string appDir = AppContext.BaseDirectory.TrimEnd('\\');
        string dataDir = DownloadService.AppDataDir;
        string cmd = $"Add-MpPreference -ExclusionPath '{appDir.Replace("'", "''")}','{dataDir.Replace("'", "''")}'";
        try
        {
            using var proc = Process.Start(new ProcessStartInfo("powershell.exe",
                $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command \"{cmd}\"")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            });
            proc?.WaitForExit(30000);
            if (proc is { HasExited: true, ExitCode: 0 })
            {
                ShowDefenderFix = false;
                StatusText = "Defender exclusion added. Click Download to try again.";
            }
            else
            {
                StatusText = "Could not add the Defender exclusion.";
            }
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            StatusText = "Cancelled — Defender exclusion not added.";
        }
        catch (Exception ex)
        {
            StatusText = $"Could not add the Defender exclusion: {ex.Message}";
        }
    }
}
