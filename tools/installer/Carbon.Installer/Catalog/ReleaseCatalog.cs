// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Installer.Catalog;

/// <summary>Combines <see cref="ChannelManifestSource"/> and <see cref="GitHubReleaseSource"/> with version deduplication.</summary>
public sealed class ReleaseCatalog : IReleaseSource
{
    private readonly IReleaseSource _manifestSource;
    private readonly IReleaseSource _githubSource;

    /// <summary>Initializes a new <see cref="ReleaseCatalog"/>.</summary>
    public ReleaseCatalog(IReleaseSource manifestSource, IReleaseSource githubSource)
    {
        ArgumentNullException.ThrowIfNull(manifestSource);
        ArgumentNullException.ThrowIfNull(githubSource);
        _manifestSource = manifestSource;
        _githubSource = githubSource;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReleaseEntry>> FetchReleasesAsync(CancellationToken cancellationToken)
    {
        List<ReleaseEntry> results = [];
        HashSet<string> seenVersions = new(StringComparer.OrdinalIgnoreCase);

        IReadOnlyList<ReleaseEntry> primary = await _manifestSource.FetchReleasesAsync(cancellationToken).ConfigureAwait(false);
        foreach (ReleaseEntry entry in primary)
        {
            if (seenVersions.Add($"{entry.Channel}:{entry.Version}"))
            {
                results.Add(entry);
            }
        }

        if (string.IsNullOrWhiteSpace(ProductIdentity.PublicKeySpkiBase64))
        {
            try
            {
                IReadOnlyList<ReleaseEntry> secondary = await _githubSource.FetchReleasesAsync(cancellationToken).ConfigureAwait(false);
                foreach (ReleaseEntry entry in secondary)
                {
                    if (seenVersions.Add($"{entry.Channel}:{entry.Version}"))
                    {
                        results.Add(entry);
                    }
                }
            }
            catch (HttpRequestException) when (results.Count > 0)
            {
            }
        }

        if (results.Count == 0)
        {
            throw new ReleaseNotFoundException($"No Windows release archive found for {ProductIdentity.DisplayName}.");
        }

        return results;
    }
}
