using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using SQLBI.Whiteboard.Core.Updates;

namespace SQLBI.Whiteboard;

internal sealed class UpdateCheckResult
{
    public string? Version { get; init; }

    public string? ETag { get; init; }

    public bool NotModified { get; init; }
}

internal static class UpdateCheckClient
{
    public const string DownloadUrl = "https://github.com/benlovely/Ostraboard/releases/";

    private const string Repository = "benlovely/Ostraboard";

    private static readonly Uri LatestReleasePage =
        new($"https://github.com/{Repository}/releases/latest");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private static readonly HttpClient FollowRedirects = CreateClient(allowAutoRedirect: true);

    private static readonly HttpClient NoRedirects = CreateClient(allowAutoRedirect: false);

    public static async Task<UpdateCheckResult?> CheckAsync(
        string? etag,
        CancellationToken cancellationToken)
    {
        var fromGitHub = await TryReadGitHubReleaseAsync(etag, cancellationToken).ConfigureAwait(false);
        if (fromGitHub is not null)
        {
            return fromGitHub;
        }

        var fromTag = await TryReadLatestTagAsync(cancellationToken).ConfigureAwait(false);
        return fromTag is null
            ? null
            : new UpdateCheckResult { Version = fromTag };
    }

    private static HttpClient CreateClient(bool allowAutoRedirect)
    {
        var client = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = allowAutoRedirect,
        })
        {
            Timeout = TimeSpan.FromSeconds(8),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Ostraboard/" + AppVersion.Informational);
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/vnd.github+json");
        return client;
    }

    private static async Task<UpdateCheckResult?> TryReadGitHubReleaseAsync(
        string? etag,
        CancellationToken cancellationToken)
    {
        var url = AppChannel.Name is null
            ? $"https://api.github.com/repos/{Repository}/releases/latest"
            : $"https://api.github.com/repos/{Repository}/releases?per_page=15";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (!string.IsNullOrWhiteSpace(etag))
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", etag);
        }

        using var response = await FollowRedirects
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotModified)
        {
            return new UpdateCheckResult { NotModified = true, ETag = etag };
        }

        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        string? tag = AppChannel.Name is null
            ? JsonSerializer.Deserialize<GitHubReleaseJson>(body, JsonOptions)?.TagName
            : ReadNewestPrereleaseTag(body);
        if (!UpdateVersion.TryParse(tag, out var version))
        {
            return null;
        }

        return new UpdateCheckResult
        {
            Version = UpdateVersion.Format(version),
            ETag = response.Headers.ETag?.ToString(),
        };
    }

    private static string? ReadNewestPrereleaseTag(string json)
    {
        try
        {
            var releases = JsonSerializer.Deserialize<GitHubReleaseJson[]>(json, JsonOptions);
            if (releases is null)
            {
                return null;
            }

            foreach (var release in releases)
            {
                if (release.Prerelease && !string.IsNullOrWhiteSpace(release.TagName))
                {
                    return release.TagName;
                }
            }

            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task<string?> TryReadLatestTagAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, LatestReleasePage);
        using var response = await NoRedirects
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        if ((int)response.StatusCode is < 300 or >= 400)
        {
            return null;
        }

        var location = response.Headers.Location;
        if (location is null)
        {
            return null;
        }

        var path = location.IsAbsoluteUri ? location.AbsolutePath : location.OriginalString;
        var tag = path.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        return UpdateVersion.TryParse(tag, out var version) ? UpdateVersion.Format(version) : null;
    }

    private sealed class GitHubReleaseJson
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; set; }

        [JsonPropertyName("prerelease")]
        public bool Prerelease { get; set; }
    }
}