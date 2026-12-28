// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Installer.Catalog;
using Carbon.Installer.Localization;

namespace Carbon.Installer.Deployment;

/// <summary>Downloads and verifies release archives with resume support.</summary>
public interface IArchiveDownloader
{
    /// <summary>Downloads <paramref name="archive"/> to <paramref name="destinationPath"/> and verifies size and SHA-256.</summary>
    Task DownloadAsync(
        ReleaseArchive archive,
        string destinationPath,
        UiLanguage language,
        IProgress<DeploymentProgress>? progress,
        CancellationToken cancellationToken);
}
