// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Contracts.Config.ModAssets.C2S;
using Carbon.Contracts.Config.ModAssets.S2C;

namespace Carbon.Abstractions.Modding;

/// <summary>
/// Server-authoritative mod asset catalog gateway consumed by packet handlers without coupling to filesystem scanning
/// or reload mechanics (ADR-071).
/// </summary>
public interface IServerModAssetStore
{
    /// <summary>Builds a <see cref="ModAssetManifestChangedEvent"/> packet describing active server mods and synced assets.</summary>
    ModAssetManifestChangedEvent CreateAssetManifest();

    /// <summary>Validates an untrusted client asset request and streams requested asset chunks via <paramref name="send"/>.</summary>
    ValueTask<ConfigRequestStatus> HandleFetchModAssetsAsync(
        FetchModAssets request,
        Func<FetchModAssetsReply, CancellationToken, ValueTask> send,
        CancellationToken cancellationToken = default);
}
