// SPDX-License-Identifier: GPL-3.0-or-later
using System.Diagnostics;
using System.IO.Compression;
using System.Security;
using System.Security.Cryptography;

namespace RaceDock.Core;

public readonly record struct UpdateDownloadProgress(long BytesReceived, long? TotalBytes);

public sealed record StagedUpdate(string Version, string ArchivePath, string StagingDirectory, string ExecutablePath);

/// <summary>
/// Downloads, verifies, extracts, and hands off Windows release packages for in-app updates. Store builds are
/// managed by Windows and never reach this path.
/// </summary>
public static class UpdateInstaller
{
    public static string UpdatesRoot => Path.Combine(AppPaths.Root, "Updates");

    public static async Task<StagedUpdate> DownloadAndStageAsync(
        ReleaseUpdate update,
        HttpClient http,
        string updatesRoot,
        IProgress<UpdateDownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsHttpsUrl(update.PackageUrl))
            throw new InvalidOperationException("This release has no downloadable Windows package.");
        if (update.ChecksumUrl is not null && !IsHttpsUrl(update.ChecksumUrl))
            throw new InvalidOperationException("The release checksum URL is not HTTPS.");

        var versionName = SanitizeVersion(update.Version);
        var versionDir = Path.Combine(updatesRoot, $"v{versionName}");
        Directory.CreateDirectory(versionDir);
        CleanupOtherVersions(updatesRoot, $"v{versionName}");

        var archivePath = Path.Combine(versionDir, $"RaceDock-v{versionName}-win-x64.zip");
        var stagingDir = Path.Combine(versionDir, "staging");
        var stagedExe = Path.Combine(stagingDir, "RaceDock.exe");

        string? expectedSha256 = null;
        if (update.ChecksumUrl is not null)
        {
            var checksumText = await http.GetStringAsync(update.ChecksumUrl, cancellationToken);
            expectedSha256 = ParseSha256(checksumText)
                ?? throw new InvalidDataException("The published release checksum could not be parsed.");
        }

        // Reuse an already-downloaded archive only when the published checksum confirms it matches.
        if (File.Exists(archivePath) && expectedSha256 is not null &&
            await VerifySha256Async(archivePath, expectedSha256, cancellationToken))
        {
            if (!File.Exists(stagedExe)) ExtractPackage(archivePath, stagingDir);
            return new StagedUpdate(update.Version, archivePath, stagingDir, stagedExe);
        }

        var partPath = $"{archivePath}.part";
        try
        {
            using var response = await http.GetAsync(update.PackageUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            var totalBytes = response.Content.Headers.ContentLength ?? update.PackageSize;
            progress?.Report(new UpdateDownloadProgress(0, totalBytes));

            await using (var remote = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var local = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true))
            {
                var buffer = new byte[65536];
                long received = 0;
                int read;
                while ((read = await remote.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    await local.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    received += read;
                    progress?.Report(new UpdateDownloadProgress(received, totalBytes));
                }
            }

            File.Move(partPath, archivePath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(partPath);
            throw;
        }

        if (expectedSha256 is not null && !await VerifySha256Async(archivePath, expectedSha256, cancellationToken))
        {
            TryDeleteFile(archivePath);
            throw new InvalidDataException("The downloaded update failed SHA-256 verification.");
        }

        ExtractPackage(archivePath, stagingDir);
        return new StagedUpdate(update.Version, archivePath, stagingDir, stagedExe);
    }

    internal static string? ParseSha256(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var token = text.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (token is null || token.Length != 64) return null;
        foreach (var ch in token)
            if (!Uri.IsHexDigit(ch)) return null;
        return token.ToLowerInvariant();
    }

    internal static async Task<bool> VerifySha256Async(string filePath, string expectedHex, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return string.Equals(Convert.ToHexString(hash), expectedHex, StringComparison.OrdinalIgnoreCase);
    }

    internal static void ExtractPackage(string archivePath, string stagingDirectory)
    {
        if (Directory.Exists(stagingDirectory)) Directory.Delete(stagingDirectory, recursive: true);
        Directory.CreateDirectory(stagingDirectory);
        var root = Path.GetFullPath(stagingDirectory);
        var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;

        using var archive = ZipFile.OpenRead(archivePath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name) || entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))
                continue;
            var destination = Path.GetFullPath(Path.Combine(root, entry.FullName));
            if (!destination.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Update archive entry '{entry.FullName}' escapes the staging directory.");
            var parent = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
            entry.ExtractToFile(destination, overwrite: true);
        }

        if (!File.Exists(Path.Combine(root, "RaceDock.exe")))
            throw new InvalidDataException("The downloaded update archive does not contain RaceDock.exe.");
    }

    public static bool CanInstallInPlace(string? processPath, bool isPackaged) =>
        !isPackaged &&
        !string.IsNullOrWhiteSpace(processPath) &&
        string.Equals(Path.GetFileName(processPath), "RaceDock.exe", StringComparison.OrdinalIgnoreCase);

    public static bool RequiresElevation(string targetDirectory)
    {
        var probe = Path.Combine(targetDirectory, $".racedock-write-{Guid.NewGuid():N}.tmp");
        try
        {
            using (File.Create(probe, 1, FileOptions.DeleteOnClose)) { }
            return false;
        }
        catch (Exception failure) when (failure is UnauthorizedAccessException or SecurityException)
        {
            return true;
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <summary>
    /// Builds a PowerShell script that waits for the running process to release its executable and singleton mutex,
    /// copies the staged files into the installation directory, relaunches RaceDock, and removes the staged payload.
    /// </summary>
    internal static string BuildWindowsUpdaterScript(
        int processId,
        string stagingDirectory,
        string targetDirectory,
        string executablePath,
        string cleanupDirectory)
    {
        return $$"""
            $ErrorActionPreference = 'Stop'
            $pidToWait = {{processId}}
            $staging = '{{EscapePowerShellSingleQuoted(stagingDirectory)}}'
            $target = '{{EscapePowerShellSingleQuoted(targetDirectory)}}'
            $executable = '{{EscapePowerShellSingleQuoted(executablePath)}}'
            $cleanup = '{{EscapePowerShellSingleQuoted(cleanupDirectory)}}'

            for ($i = 0; $i -lt 120; $i++) {
                if (-not (Get-Process -Id $pidToWait -ErrorAction SilentlyContinue)) { break }
                Start-Sleep -Milliseconds 250
            }

            $copied = $false
            for ($attempt = 0; $attempt -lt 20; $attempt++) {
                try {
                    Copy-Item -Path (Join-Path $staging '*') -Destination $target -Recurse -Force
                    $copied = $true
                    break
                } catch {
                    Start-Sleep -Milliseconds 250
                }
            }
            if (-not $copied) { exit 1 }

            Start-Process -FilePath $executable -WorkingDirectory $target
            Remove-Item -LiteralPath $cleanup -Recurse -Force -ErrorAction SilentlyContinue
            Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue
            """;
    }

    public static void LaunchReplacement(StagedUpdate staged, string targetDirectory, string executablePath, int processId)
    {
        var versionDir = Path.GetDirectoryName(staged.ArchivePath)
            ?? throw new InvalidOperationException("Staged archive has no parent directory.");
        var updatesRoot = Path.GetDirectoryName(versionDir) ?? versionDir;
        Directory.CreateDirectory(updatesRoot);
        var scriptPath = Path.Combine(updatesRoot, $"apply-update-{Guid.NewGuid():N}.ps1");
        var script = BuildWindowsUpdaterScript(processId, staged.StagingDirectory, targetDirectory, executablePath, versionDir);
        File.WriteAllText(scriptPath, script, System.Text.Encoding.UTF8);

        var elevate = RequiresElevation(targetDirectory);
        var info = new ProcessStartInfo("powershell.exe")
        {
            Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
            WorkingDirectory = updatesRoot,
            UseShellExecute = elevate,
            CreateNoWindow = !elevate,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        if (elevate) info.Verb = "runas";

        try
        {
            Process.Start(info);
        }
        catch
        {
            TryDeleteFile(scriptPath);
            throw;
        }
    }

    private static string EscapePowerShellSingleQuoted(string value) => value.Replace("'", "''");

    private static bool IsHttpsUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    private static string SanitizeVersion(string version)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(version.Where(ch => Array.IndexOf(invalid, ch) < 0).ToArray());
    }

    private static void CleanupOtherVersions(string updatesRoot, string keepDirectoryName)
    {
        try
        {
            foreach (var directory in Directory.EnumerateDirectories(updatesRoot, "v*"))
            {
                if (string.Equals(Path.GetFileName(directory), keepDirectoryName, StringComparison.OrdinalIgnoreCase))
                    continue;
                Directory.Delete(directory, recursive: true);
            }
            foreach (var script in Directory.EnumerateFiles(updatesRoot, "apply-update-*.ps1"))
                TryDeleteFile(script);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException) { }
    }
}
