// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Installer.Catalog;
using Carbon.Installer.Localization;
using Xunit;

namespace Carbon.Installer.Tests;

public sealed class ReleaseCatalogTests
{
    [Fact]
    public void ParseChecksumsFile_ExtractsDigestsForDesktopArchives()
    {
        string sha = new('a', 64);
        string content = $"{sha}  carbon-desktop-v0.2.0-win-x64.zip\n{new string('b', 64)} *dist/carbon-installer-v0.2.0-win-x64.msi\n";

        Dictionary<string, string> parsed = ManifestValidator.ParseChecksumsFile(content);

        Assert.Equal(2, parsed.Count);
        Assert.Equal(sha, parsed["carbon-desktop-v0.2.0-win-x64.zip"]);
        Assert.Equal(new string('b', 64), parsed["carbon-installer-v0.2.0-win-x64.msi"]);
    }

    [Fact]
    public async Task ReleaseCatalog_ResolvesPublishedAndDraftReleasesWithApiStreamUrls()
    {
        byte[] zipBytes = Encoding.UTF8.GetBytes("carbon-release-archive");
        string sha = Convert.ToHexStringLower(SHA256.HashData(zipBytes));
        string zipName = RuntimeInformation.OSArchitecture == Architecture.Arm64
            ? "carbon-desktop-v0.2.0-win-arm64.zip"
            : "carbon-desktop-v0.2.0-win-x64.zip";
        string draftZipName = RuntimeInformation.OSArchitecture == Architecture.Arm64
            ? "carbon-desktop-v0.3.0-win-arm64.zip"
            : "carbon-desktop-v0.3.0-win-x64.zip";

        string zipUrl = $"https://github.com/ppn-systems/carbon/releases/download/v0.2.0/{zipName}";
        string sumsUrl = "https://github.com/ppn-systems/carbon/releases/download/v0.2.0/SHA256SUMS.txt";
        string draftApiAssetUrl = "https://api.github.com/repos/ppn-systems/carbon/releases/assets/9001";
        string draftApiSumsUrl = "https://api.github.com/repos/ppn-systems/carbon/releases/assets/9002";
        string manifestUrl = $"{ProductIdentity.StableChannelBaseUrl.TrimEnd('/')}/{ProductIdentity.Slug}-latest.json";

        Assert.True(GitHubReleaseSource.TryBuildApiUrl(ProductIdentity.RepositoryUrl, out string apiUrl));

        string apiJson = JsonSerializer.Serialize(new[]
        {
            new GitHubReleaseDocument
            {
                TagName = "v0.2.0",
                Name = "Carbon v0.2.0",
                Draft = false,
                Prerelease = false,
                HtmlUrl = "https://github.com/ppn-systems/carbon/releases/tag/v0.2.0",
                Assets =
                [
                    new GitHubAssetEntry
                    {
                        Name = zipName,
                        BrowserDownloadUrl = zipUrl,
                        Size = zipBytes.Length,
                        Digest = null,
                    },
                    new GitHubAssetEntry
                    {
                        Name = "SHA256SUMS.txt",
                        BrowserDownloadUrl = sumsUrl,
                        Size = 128,
                    },
                ],
            },
            new GitHubReleaseDocument
            {
                TagName = string.Empty,
                Name = "Carbon 0.3.0",
                Draft = true,
                Prerelease = false,
                HtmlUrl = "https://github.com/ppn-systems/carbon/releases/tag/untagged",
                Assets =
                [
                    new GitHubAssetEntry
                    {
                        Name = draftZipName,
                        BrowserDownloadUrl = "https://github.com/ppn-systems/carbon/releases/download/untagged/" + draftZipName,
                        ApiUrl = draftApiAssetUrl,
                        Size = zipBytes.Length,
                        Digest = null,
                    },
                    new GitHubAssetEntry
                    {
                        Name = "SHA256SUMS.txt",
                        BrowserDownloadUrl = "https://github.com/ppn-systems/carbon/releases/download/untagged/SHA256SUMS.txt",
                        ApiUrl = draftApiSumsUrl,
                        Size = 128,
                    },
                ],
            },
        });

        using StubCatalogHandler handler = new(
            manifestUrl,
            apiUrl,
            apiJson,
            sumsUrl,
            $"{sha}  {zipName}\n",
            draftApiSumsUrl,
            $"{sha}  {draftZipName}\n",
            expectedToken: "ghp_test_token");
        using HttpClient httpClient = new(handler);
        ReleaseCatalog catalog = new(
            new ChannelManifestSource(httpClient),
            new GitHubReleaseSource(httpClient, "ghp_test_token"));

        IReadOnlyList<ReleaseEntry> releases = await catalog.FetchReleasesAsync(CancellationToken.None).ConfigureAwait(true);

        Assert.Equal(2, releases.Count);
        Assert.Equal("0.2.0", releases[0].Version);
        Assert.False(releases[0].IsDraft);
        Assert.False(releases[0].Archive.RequiresApiStreamAccept);
        Assert.Equal(sha, releases[0].Archive.Sha256);

        Assert.Equal("0.3.0", releases[1].Version);
        Assert.True(releases[1].IsDraft);
        Assert.True(releases[1].Archive.RequiresApiStreamAccept);
        Assert.Equal(draftApiAssetUrl, releases[1].Archive.Url);
        Assert.Equal(sha, releases[1].Archive.Sha256);
        Assert.Contains("Draft", releases[1].FormatLabel(UiLanguage.English, isRecommended: false), StringComparison.Ordinal);
        Assert.Contains("Bản nháp", releases[1].FormatLabel(UiLanguage.Vietnamese, isRecommended: false), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GitHubReleaseSource_FallsBackToUnauthenticatedWhenTokenIsRejected()
    {
        byte[] zipBytes = Encoding.UTF8.GetBytes("carbon-release-archive");
        string sha = Convert.ToHexStringLower(SHA256.HashData(zipBytes));
        string zipName = RuntimeInformation.OSArchitecture == Architecture.Arm64
            ? "carbon-desktop-v0.2.0-win-arm64.zip"
            : "carbon-desktop-v0.2.0-win-x64.zip";
        string zipUrl = $"https://github.com/ppn-systems/carbon/releases/download/v0.2.0/{zipName}";

        Assert.True(GitHubReleaseSource.TryBuildApiUrl(ProductIdentity.RepositoryUrl, out string apiUrl));
        string apiJson = JsonSerializer.Serialize(new[]
        {
            new GitHubReleaseDocument
            {
                TagName = "v0.2.0",
                Draft = false,
                Prerelease = false,
                HtmlUrl = "https://github.com/ppn-systems/carbon/releases/tag/v0.2.0",
                Assets =
                [
                    new GitHubAssetEntry
                    {
                        Name = zipName,
                        BrowserDownloadUrl = zipUrl,
                        Size = zipBytes.Length,
                        Digest = $"sha256:{sha}",
                    },
                ],
            },
        });

        using RejectBadTokenHandler handler = new(apiUrl, apiJson);
        using HttpClient httpClient = new(handler);
        GitHubReleaseSource source = new(httpClient, "bad_token");

        IReadOnlyList<ReleaseEntry> releases = await source.FetchReleasesAsync(CancellationToken.None).ConfigureAwait(true);

        Assert.Single(releases);
        Assert.Equal("0.2.0", releases[0].Version);
        Assert.True(handler.RetriedWithoutToken);
    }

    private sealed class StubCatalogHandler(
        string manifestUrl,
        string apiUrl,
        string apiJson,
        string sumsUrl,
        string sumsText,
        string draftSumsUrl,
        string draftSumsText,
        string expectedToken)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri?.ToString() ?? string.Empty;
            if (string.Equals(url, manifestUrl, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            if (string.Equals(url, apiUrl, StringComparison.OrdinalIgnoreCase))
            {
                if (!string.Equals(request.Headers.Authorization?.Parameter, expectedToken, StringComparison.Ordinal))
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(apiJson, Encoding.UTF8, "application/json"),
                });
            }

            if (string.Equals(url, sumsUrl, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(sumsText, Encoding.UTF8, "text/plain"),
                });
            }

            if (string.Equals(url, draftSumsUrl, StringComparison.OrdinalIgnoreCase))
            {
                bool hasAccept = false;
                foreach (System.Net.Http.Headers.MediaTypeWithQualityHeaderValue media in request.Headers.Accept)
                {
                    if (string.Equals(media.MediaType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
                    {
                        hasAccept = true;
                        break;
                    }
                }

                if (!hasAccept || !string.Equals(request.Headers.Authorization?.Parameter, expectedToken, StringComparison.Ordinal))
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest));
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(draftSumsText, Encoding.UTF8, "text/plain"),
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private sealed class RejectBadTokenHandler(string apiUrl, string apiJson) : HttpMessageHandler
    {
        public bool RetriedWithoutToken { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri?.ToString() ?? string.Empty;
            if (!string.Equals(url, apiUrl, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            if (request.Headers.Authorization is not null)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            }

            this.RetriedWithoutToken = true;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(apiJson, Encoding.UTF8, "application/json"),
            });
        }
    }
}
