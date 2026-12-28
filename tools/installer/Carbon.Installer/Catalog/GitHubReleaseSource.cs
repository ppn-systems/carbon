// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Installer.Catalog;

/// <summary>Resolves installable Windows Carbon Desktop releases (Stable, Pre-release, and authenticated Drafts) from GitHub.</summary>
public sealed partial class GitHubReleaseSource : IReleaseSource
{
    private const string ChecksumsAssetName = "SHA256SUMS.txt";
    private readonly HttpClient _httpClient;
    private readonly string? _githubToken;

    /// <summary>Initializes a new <see cref="GitHubReleaseSource"/>.</summary>
    public GitHubReleaseSource(HttpClient httpClient, string? githubToken = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
        _githubToken = string.IsNullOrWhiteSpace(githubToken) ? null : githubToken.Trim();
    }

    /// <summary>Attempts to build the GitHub Releases API endpoint for <paramref name="repositoryUrl"/>.</summary>
    public static bool TryBuildApiUrl(string? repositoryUrl, out string apiUrl)
    {
        apiUrl = string.Empty;
        if (!Uri.TryCreate(repositoryUrl, UriKind.Absolute, out Uri? uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string[] segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2)
        {
            return false;
        }

        apiUrl = $"https://api.github.com/repos/{segments[0]}/{segments[1]}/releases?per_page=15";
        return true;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReleaseEntry>> FetchReleasesAsync(CancellationToken cancellationToken)
    {
        if (!TryBuildApiUrl(ProductIdentity.RepositoryUrl, out string apiUrl))
        {
            return [];
        }

        string? activeToken = _githubToken;
        using HttpResponseMessage response = await this.SendApiGetWithFallbackAsync(apiUrl, activeToken, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden && !string.IsNullOrEmpty(activeToken))
        {
            activeToken = null;
            using HttpResponseMessage unauthResponse = await this.SendApiGetAsync(apiUrl, token: null, acceptOctetStream: false, cancellationToken).ConfigureAwait(false);
            _ = unauthResponse.EnsureSuccessStatusCode();
            string unauthJson = await unauthResponse.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return await this.ParseAndResolveChecksumsAsync(unauthJson, token: null, cancellationToken).ConfigureAwait(false);
        }

        _ = response.EnsureSuccessStatusCode();
        string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return await this.ParseAndResolveChecksumsAsync(json, activeToken, cancellationToken).ConfigureAwait(false);
    }

    internal static List<ReleaseEntry> ParseReleases(
        string json,
        Architecture architecture,
        out Dictionary<string, (string Url, bool RequiresApiStream)> checksumSourcesByKey)
    {
        checksumSourcesByKey = new Dictionary<string, (string Url, bool RequiresApiStream)>(StringComparer.OrdinalIgnoreCase);
        GitHubReleaseDocument[] releases = JsonSerializer.Deserialize(json, GitHubReleaseJsonContext.Default.GitHubReleaseDocumentArray)
            ?? [];

        string primarySuffix = architecture == Architecture.Arm64 ? "-win-arm64.zip" : "-win-x64.zip";
        List<ReleaseEntry> stable = [];
        List<ReleaseEntry> prereleases = [];
        List<ReleaseEntry> drafts = [];

        foreach (GitHubReleaseDocument release in releases)
        {
            if (string.Equals(release.TagName, "channel-stable", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            GitHubAssetEntry? asset = FindDesktopArchiveAsset(release.Assets, primarySuffix, release.Draft);
            if (asset is null && architecture == Architecture.Arm64)
            {
                asset = FindDesktopArchiveAsset(release.Assets, "-win-x64.zip", release.Draft);
            }

            if (asset is null)
            {
                continue;
            }

            string versionText = ExtractVersion(release, asset.Name);
            bool useApiStream = release.Draft && ManifestValidator.IsHttpsUrl(asset.ApiUrl);
            string downloadUrl = useApiStream ? asset.ApiUrl : asset.BrowserDownloadUrl;
            if (!ManifestValidator.IsHttpsUrl(downloadUrl))
            {
                continue;
            }

            string sha256 = string.Empty;
            if (!string.IsNullOrWhiteSpace(asset.Digest)
                && asset.Digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
            {
                string candidate = asset.Digest["sha256:".Length..].Trim();
                if (ManifestValidator.IsValidSha256(candidate))
                {
                    sha256 = candidate.ToLowerInvariant();
                }
            }

            string channel = release.Draft ? "draft" : (release.Prerelease ? "prerelease" : "stable");
            if (string.IsNullOrEmpty(sha256))
            {
                GitHubAssetEntry? sumsAsset = FindAssetByName(release.Assets, ChecksumsAssetName, release.Draft);
                if (sumsAsset is not null)
                {
                    bool sumsUseApi = release.Draft && ManifestValidator.IsHttpsUrl(sumsAsset.ApiUrl);
                    string sumsUrl = sumsUseApi ? sumsAsset.ApiUrl : sumsAsset.BrowserDownloadUrl;
                    if (ManifestValidator.IsHttpsUrl(sumsUrl))
                    {
                        checksumSourcesByKey[$"{channel}:{versionText}"] = (sumsUrl, sumsUseApi);
                    }
                }
            }

            ReleaseEntry entry = new(
                Version: versionText,
                Channel: channel,
                IsPrerelease: release.Prerelease,
                ReleaseNotesUrl: ManifestValidator.IsHttpsUrl(release.HtmlUrl) ? release.HtmlUrl : string.Empty,
                Archive: new ReleaseArchive(
                    asset.Name,
                    downloadUrl,
                    sha256,
                    asset.Size,
                    RequiresApiStreamAccept: useApiStream),
                IsDraft: release.Draft);

            if (release.Draft)
            {
                drafts.Add(entry);
            }
            else if (release.Prerelease)
            {
                prereleases.Add(entry);
            }
            else
            {
                stable.Add(entry);
            }
        }

        List<ReleaseEntry> ordered = new(stable.Count + prereleases.Count + drafts.Count);
        ordered.AddRange(stable);
        ordered.AddRange(prereleases);
        ordered.AddRange(drafts);
        return ordered;
    }

    private async Task<List<ReleaseEntry>> ParseAndResolveChecksumsAsync(
        string json,
        string? token,
        CancellationToken cancellationToken)
    {
        List<ReleaseEntry> entries = ParseReleases(
            json,
            RuntimeInformation.OSArchitecture,
            out Dictionary<string, (string Url, bool RequiresApiStream)> checksumSourcesByKey);

        for (int i = 0; i < entries.Count; i++)
        {
            ReleaseEntry entry = entries[i];
            if (!string.IsNullOrWhiteSpace(entry.Archive.Sha256))
            {
                continue;
            }

            if (!checksumSourcesByKey.TryGetValue($"{entry.Channel}:{entry.Version}", out (string Url, bool RequiresApiStream) source))
            {
                continue;
            }

            try
            {
                using HttpResponseMessage sumsResp = await this.SendApiGetAsync(
                    source.Url,
                    token,
                    acceptOctetStream: source.RequiresApiStream,
                    cancellationToken).ConfigureAwait(false);
                if (sumsResp.IsSuccessStatusCode)
                {
                    string sumsText = await sumsResp.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                    Dictionary<string, string> map = ManifestValidator.ParseChecksumsFile(sumsText);
                    if (map.TryGetValue(entry.Archive.FileName, out string? sha))
                    {
                        entries[i] = entry with { Archive = entry.Archive with { Sha256 = sha } };
                    }
                }
            }
            catch (HttpRequestException)
            {
            }
        }

        return entries;
    }

    private Task<HttpResponseMessage> SendApiGetWithFallbackAsync(string url, string? token, CancellationToken cancellationToken) =>
        this.SendApiGetAsync(url, token, acceptOctetStream: false, cancellationToken);

    private async Task<HttpResponseMessage> SendApiGetAsync(
        string url,
        string? token,
        bool acceptOctetStream,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, url);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("Carbon-Installer", "1.0"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(
            acceptOctetStream ? "application/octet-stream" : "application/vnd.github+json"));

        if (!string.IsNullOrWhiteSpace(token)
            && request.RequestUri is { Host: string host }
            && string.Equals(host, "api.github.com", StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private static string ExtractVersion(GitHubReleaseDocument release, string assetFileName)
    {
        string rawTag = release.TagName.Trim().TrimStart('v', 'V');
        if (SemanticVersion.TryParse(rawTag, out _))
        {
            return rawTag;
        }

        Match nameMatch = SemVerSearchRegex().Match(release.Name);
        if (nameMatch.Success && SemanticVersion.TryParse(nameMatch.Value, out _))
        {
            return nameMatch.Value;
        }

        Match assetMatch = SemVerSearchRegex().Match(assetFileName);
        if (assetMatch.Success && SemanticVersion.TryParse(assetMatch.Value, out _))
        {
            return assetMatch.Value;
        }

        return release.Draft ? "0.0.0-draft" : "0.0.0";
    }

    private static GitHubAssetEntry? FindDesktopArchiveAsset(List<GitHubAssetEntry> assets, string archSuffix, bool isDraft)
    {
        foreach (GitHubAssetEntry asset in assets)
        {
            bool hasValidUrl = isDraft
                ? (ManifestValidator.IsHttpsUrl(asset.ApiUrl) || ManifestValidator.IsHttpsUrl(asset.BrowserDownloadUrl))
                : ManifestValidator.IsHttpsUrl(asset.BrowserDownloadUrl);

            if (asset.Size > 0
                && hasValidUrl
                && asset.Name.StartsWith("carbon-desktop-", StringComparison.OrdinalIgnoreCase)
                && asset.Name.EndsWith(archSuffix, StringComparison.OrdinalIgnoreCase))
            {
                return asset;
            }
        }

        return null;
    }

    private static GitHubAssetEntry? FindAssetByName(List<GitHubAssetEntry> assets, string name, bool isDraft)
    {
        foreach (GitHubAssetEntry asset in assets)
        {
            bool hasValidUrl = isDraft
                ? (ManifestValidator.IsHttpsUrl(asset.ApiUrl) || ManifestValidator.IsHttpsUrl(asset.BrowserDownloadUrl))
                : ManifestValidator.IsHttpsUrl(asset.BrowserDownloadUrl);

            if (asset.Size > 0
                && hasValidUrl
                && string.Equals(asset.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return asset;
            }
        }

        return null;
    }

    [GeneratedRegex(@"\d+\.\d+(?:\.\d+)?(?:-[0-9A-Za-z.-]+)?")]
    private static partial Regex SemVerSearchRegex();
}
