// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Installer.Catalog;

/// <summary>Resolves releases from the optional signed <c>carbon-latest.json</c> manifest.</summary>
public sealed class ChannelManifestSource : IReleaseSource
{
    private readonly HttpClient _httpClient;

    /// <summary>Initializes a new <see cref="ChannelManifestSource"/>.</summary>
    public ChannelManifestSource(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReleaseEntry>> FetchReleasesAsync(CancellationToken cancellationToken)
    {
        string manifestUrl = $"{ProductIdentity.StableChannelBaseUrl.TrimEnd('/')}/{ProductIdentity.Slug}-latest.json";
        try
        {
            string manifestJson = await _httpClient.GetStringAsync(manifestUrl, cancellationToken).ConfigureAwait(false);
            if (!ManifestValidator.TryValidate(
                    manifestJson,
                    ProductIdentity.Slug,
                    ProductIdentity.PublicKeySpkiBase64,
                    out ChannelManifestDocument? manifest,
                    out string? error)
                || manifest is null)
            {
                throw new InvalidOperationException(error ?? "Release manifest verification failed.");
            }

            string targetKey = RuntimeInformation.OSArchitecture == Architecture.Arm64 && manifest.Artifacts.ContainsKey("win-arm64")
                ? "win-arm64"
                : "win-x64";

            if (!manifest.Artifacts.TryGetValue(targetKey, out ChannelArchiveEntry? dto))
            {
                return [];
            }

            ReleaseArchive archive = new(dto.FileName, dto.Url, dto.Sha256, dto.SizeBytes);
            return
            [
                new ReleaseEntry(
                    manifest.Version,
                    manifest.Channel,
                    IsPrerelease: false,
                    manifest.ReleaseNotesUrl,
                    archive),
            ];
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            if (!string.IsNullOrWhiteSpace(ProductIdentity.PublicKeySpkiBase64))
            {
                throw;
            }

            return [];
        }
    }
}
