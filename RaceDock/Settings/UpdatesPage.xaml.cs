// SPDX-License-Identifier: GPL-3.0-or-later
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using RaceDock.Core;
using Wpf.Ui.Controls;

namespace RaceDock.App.Settings;

/// <summary>
/// Shows the release notes that ship with the build. Builds installed from the project's own downloads also
/// check whether a newer release was published and can download and install the update in place; Store
/// installations update through the Store and never ask.
/// </summary>
public sealed partial class UpdatesPage : Page
{
    private bool _checked;
    private ReleaseUpdate? _available;
    private StagedUpdate? _staged;
    private CancellationTokenSource? _downloadCts;

    public UpdatesPage()
    {
        InitializeComponent();
        var notes = ReleaseNotes.Parse(ChangelogText.Read());
        ReleaseList.ItemsSource = notes;
        SubtitleText.Text = notes.Count == 0
            ? $"RaceDock {AppVersion.Display}."
            : $"Release notes for RaceDock {AppVersion.Display} and earlier versions.";
        if (!UpdateProbe.IsSupported) return;
        UpdateCard.Visibility = Visibility.Visible;
        UpdateStatusText.Text = $"RaceDock {AppVersion.Display}";
        UpdateDetailText.Text = "Checking for a newer release\u2026";
        Loaded += async (_, _) =>
        {
            if (_checked) return;
            _checked = true;
            await CheckAsync(refresh: false);
        };
    }

    private async void Check_Click(object sender, RoutedEventArgs e) => await CheckAsync(refresh: true);

    private async Task CheckAsync(bool refresh)
    {
        if (_downloadCts is not null) return;
        CheckButton.IsEnabled = false;
        ActionButton.Visibility = Visibility.Collapsed;
        UpdateLink.Visibility = Visibility.Collapsed;
        DownloadProgress.Visibility = Visibility.Collapsed;
        UpdateDetailText.Text = "Checking for a newer release\u2026";
        try
        {
            ShowResult(await UpdateProbe.CheckAsync(refresh));
        }
        catch (Exception failure)
        {
            AppLog.Warning("Update", "The published releases could not be read.", failure);
            UpdateDetailText.Text = "The published releases could not be reached. Try again later.";
        }
        finally
        {
            CheckButton.IsEnabled = true;
        }
    }

    private void ShowResult(ReleaseUpdate? update)
    {
        _available = update;
        if (_staged is not null && !string.Equals(_staged.Version, update?.Version, StringComparison.OrdinalIgnoreCase))
            _staged = null;

        if (update is null)
        {
            UpdateStatusText.Text = $"RaceDock {AppVersion.Display}";
            UpdateDetailText.Text = "This is the latest release.";
            return;
        }

        UpdateLink.NavigateUri = update.Url;
        UpdateLink.Visibility = Visibility.Visible;

        if (_staged is not null)
        {
            ShowStagedState(update, _staged);
            return;
        }

        UpdateStatusText.Text = $"RaceDock {update.Version} is available";
        if (update.PackageUrl is not null)
        {
            var sizeNote = update.PackageSize is > 0 ? $" ({FormatMegabytes(update.PackageSize.Value)})" : "";
            UpdateDetailText.Text = $"You are running {AppVersion.Display}. Download the update{sizeNote} or open the release page.";
            ActionButton.Appearance = ControlAppearance.Primary;
            ActionButton.Content = "Download update";
            ActionButton.Icon = new SymbolIcon(SymbolRegular.ArrowDownload24);
            ActionButton.Visibility = Visibility.Visible;
        }
        else
        {
            UpdateDetailText.Text = $"You are running {AppVersion.Display}. Download the new release to update.";
            ActionButton.Visibility = Visibility.Collapsed;
        }
    }

    private async void Action_Click(object sender, RoutedEventArgs e)
    {
        if (_downloadCts is not null)
        {
            _downloadCts.Cancel();
            return;
        }
        if (_staged is not null)
        {
            await InstallStagedAsync(_staged);
            return;
        }
        if (_available is { PackageUrl: not null } update)
            await DownloadUpdateAsync(update);
    }

    private async Task DownloadUpdateAsync(ReleaseUpdate update)
    {
        _downloadCts = new CancellationTokenSource();
        CheckButton.IsEnabled = false;
        UpdateLink.Visibility = Visibility.Collapsed;
        ActionButton.Appearance = ControlAppearance.Secondary;
        ActionButton.Content = "Cancel";
        ActionButton.Icon = new SymbolIcon(SymbolRegular.Dismiss24);
        ActionButton.Visibility = Visibility.Visible;
        DownloadProgress.IsIndeterminate = update.PackageSize is not > 0;
        DownloadProgress.Value = 0;
        DownloadProgress.Visibility = Visibility.Visible;
        UpdateStatusText.Text = $"Downloading RaceDock {update.Version}";
        UpdateDetailText.Text = "Starting download\u2026";

        var progress = new Progress<UpdateDownloadProgress>(state =>
        {
            if (_downloadCts is null) return;
            if (state.TotalBytes is > 0 and var total)
            {
                DownloadProgress.IsIndeterminate = false;
                var percent = Math.Clamp((double)state.BytesReceived / total * 100.0, 0, 100);
                DownloadProgress.Value = percent;
                UpdateDetailText.Text = state.BytesReceived >= total
                    ? "Verifying checksum and extracting\u2026"
                    : $"Downloading\u2026 {percent:0}% ({FormatMegabytes(state.BytesReceived)} / {FormatMegabytes(total)})";
            }
            else
            {
                DownloadProgress.IsIndeterminate = true;
                UpdateDetailText.Text = state.BytesReceived > 0
                    ? $"Downloading\u2026 {FormatMegabytes(state.BytesReceived)}"
                    : "Downloading\u2026";
            }
        });

        try
        {
            var staged = await UpdateProbe.DownloadAsync(update, progress, _downloadCts.Token);
            _staged = staged;
            DownloadProgress.Visibility = Visibility.Collapsed;
            ShowStagedState(update, staged);
        }
        catch (OperationCanceledException)
        {
            DownloadProgress.Visibility = Visibility.Collapsed;
            ShowResult(update);
            UpdateDetailText.Text = "Download cancelled.";
        }
        catch (Exception failure)
        {
            AppLog.Warning("Update", $"Could not download RaceDock {update.Version}.", failure);
            DownloadProgress.Visibility = Visibility.Collapsed;
            ShowResult(update);
            UpdateDetailText.Text = $"Download failed: {failure.Message}";
        }
        finally
        {
            _downloadCts?.Dispose();
            _downloadCts = null;
            CheckButton.IsEnabled = true;
        }
    }

    private void ShowStagedState(ReleaseUpdate update, StagedUpdate staged)
    {
        UpdateStatusText.Text = $"RaceDock {update.Version} is ready";
        ActionButton.Appearance = ControlAppearance.Primary;
        ActionButton.Visibility = Visibility.Visible;
        UpdateLink.NavigateUri = update.Url;
        UpdateLink.Visibility = Visibility.Visible;

        if (UpdateProbe.CanInstallInPlace)
        {
            UpdateDetailText.Text = "Verified and extracted. RaceDock will close, replace itself, and restart.";
            ActionButton.Content = "Install & restart";
            ActionButton.Icon = new SymbolIcon(SymbolRegular.ArrowClockwise24);
        }
        else
        {
            UpdateDetailText.Text = $"Verified and saved to {Path.GetDirectoryName(staged.ArchivePath)}.";
            ActionButton.Content = "Open folder";
            ActionButton.Icon = new SymbolIcon(SymbolRegular.FolderOpen24);
        }
    }

    private async Task InstallStagedAsync(StagedUpdate staged)
    {
        if (!UpdateProbe.CanInstallInPlace)
        {
            var folder = Path.GetDirectoryName(staged.ArchivePath);
            if (!string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder))
                Process.Start(new ProcessStartInfo("explorer.exe", folder) { UseShellExecute = true });
            return;
        }

        var executablePath = Environment.ProcessPath;
        var targetDirectory = Path.GetDirectoryName(executablePath);
        if (string.IsNullOrWhiteSpace(executablePath) || string.IsNullOrWhiteSpace(targetDirectory))
        {
            UpdateDetailText.Text = "Could not locate the running executable.";
            return;
        }

        ActionButton.IsEnabled = false;
        CheckButton.IsEnabled = false;
        try
        {
            UpdateInstaller.LaunchReplacement(staged, targetDirectory, executablePath, Environment.ProcessId);
            if (System.Windows.Application.Current is App app) await app.ShutdownAsync();
            else System.Windows.Application.Current.Shutdown();
        }
        catch (Win32Exception failure) when (failure.NativeErrorCode == 1223)
        {
            UpdateDetailText.Text = "Administrator permission is needed to update this folder.";
            ActionButton.IsEnabled = true;
            CheckButton.IsEnabled = true;
        }
        catch (Exception failure)
        {
            AppLog.Warning("Update", "Could not start the update installer.", failure);
            UpdateDetailText.Text = $"Could not start the update: {failure.Message}";
            ActionButton.IsEnabled = true;
            CheckButton.IsEnabled = true;
        }
    }

    private static string FormatMegabytes(long bytes) => $"{bytes / (1024.0 * 1024.0):0.0} MB";
}
