// SPDX-License-Identifier: GPL-3.0-or-later
using System.Globalization;
using System.Net.Http;
using System.Text.Json.Nodes;

namespace RaceDock.Core;

/// <summary>A published release that is newer than the running build.</summary>
public sealed record ReleaseUpdate(
    string Version,
    string Url,
    string? PackageUrl = null,
    long? PackageSize = null,
    string? ChecksumUrl = null);

/// <summary>
/// Compares the running build against the published releases. Store installations update through the Store,
/// so this is only used by builds installed from the project's own downloads.
/// </summary>
public static class UpdateCheck
{
    /// <summary>
    /// Compares release numbers only. A prerelease suffix is ignored, because the published releases are
    /// stable versions and an unparsable value must not be reported as an update.
    /// </summary>
    public static bool IsNewer(string? candidate, string? current) =>
        TryParse(candidate, out var latest) && TryParse(current, out var running) && latest > running;

    private static bool TryParse(string? value, out Version version)
    {
        version = new Version(0, 0);
        var text = ReleaseNotes.Normalize(value);
        var suffix = text.IndexOf('-');
        if (suffix >= 0) text = text[..suffix];
        return Version.TryParse(text, out version!);
    }
}

/// <summary>Reads the latest published release from the project's GitHub repository.</summary>
public sealed class GitHubReleaseClient : IDisposable
{
    private const string LatestReleaseUrl = "https://api.github.com/repos/Foxtrot47/RaceDock/releases/latest";

    private readonly HttpClient _http;
    private readonly bool _ownsHttp;

    public GitHubReleaseClient(HttpClient? httpClient = null)
    {
        _ownsHttp = httpClient is null;
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        _http.DefaultRequestHeaders.UserAgent.TryParseAdd(BrowserUserAgent.Value);
        _http.DefaultRequestHeaders.Accept.TryParseAdd("application/vnd.github+json");
    }

    /// <summary>Returns the published release when it is newer than <paramref name="currentVersion"/>.</summary>
    public async Task<ReleaseUpdate?> GetNewerReleaseAsync(string currentVersion, CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync(LatestReleaseUrl, cancellationToken);
        response.EnsureSuccessStatusCode();
        var payload = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken)) as JsonObject;
        return ParseRelease(payload, currentVersion);
    }

    internal static ReleaseUpdate? ParseRelease(JsonObject? payload, string currentVersion)
    {
        var tag = JsonSupport.String(payload?["tag_name"]);
        if (!UpdateCheck.IsNewer(tag, currentVersion)) return null;
        var version = ReleaseNotes.Normalize(tag);
        var url = HttpsUrl(JsonSupport.String(payload?["html_url"])) ?? "https://github.com/Foxtrot47/RaceDock/releases";
        var (packageUrl, packageSize, checksumUrl) = FindWindowsPackage(payload?["assets"] as JsonArray, version);
        return new(version, url, packageUrl, packageSize, checksumUrl);
    }

    private static (string? PackageUrl, long? PackageSize, string? ChecksumUrl) FindWindowsPackage(JsonArray? assets, string version)
    {
        if (assets is null) return (null, null, null);
        var expectedName = $"RaceDock-v{version}-win-x64.zip";
        JsonObject? package = null;
        foreach (var item in assets.OfType<JsonObject>())
        {
            var name = JsonSupport.String(item["name"]);
            if (name is null || HttpsUrl(JsonSupport.String(item["browser_download_url"])) is null) continue;
            if (string.Equals(name, expectedName, StringComparison.OrdinalIgnoreCase))
            {
                package = item;
                break;
            }
            if (package is null &&
                name.StartsWith("RaceDock-", StringComparison.OrdinalIgnoreCase) &&
                name.EndsWith("-win-x64.zip", StringComparison.OrdinalIgnoreCase))
            {
                package = item;
            }
        }
        if (package is null) return (null, null, null);

        var packageName = JsonSupport.String(package["name"])!;
        var packageUrl = HttpsUrl(JsonSupport.String(package["browser_download_url"]));
        long? packageSize = long.TryParse(JsonSupport.String(package["size"]), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedSize) && parsedSize > 0
            ? parsedSize
            : null;
        var checksumName = $"{packageName}.sha256";
        var checksumUrl = assets.OfType<JsonObject>()
            .Where(item => string.Equals(JsonSupport.String(item["name"]), checksumName, StringComparison.OrdinalIgnoreCase))
            .Select(item => HttpsUrl(JsonSupport.String(item["browser_download_url"])))
            .FirstOrDefault(value => value is not null);
        return (packageUrl, packageSize, checksumUrl);
    }

    private static string? HttpsUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps ? uri.AbsoluteUri : null;

    public void Dispose()
    {
        if (_ownsHttp) _http.Dispose();
    }
}
