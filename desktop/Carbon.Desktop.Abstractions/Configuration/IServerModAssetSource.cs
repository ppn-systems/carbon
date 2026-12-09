// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Modding.Assets;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Server-synced community mod resource packs active for the current session (ADR-071).
/// </summary>
public interface IServerModAssetSource
{
    /// <summary>Gets the latest verified server mod asset snapshot (empty when offline or before sync).</summary>
    SyncedServerModAssets ServerModAssets { get; }

    /// <summary>Gets the current server mod asset transfer progress.</summary>
    ModAssetSyncProgress ServerModAssetSyncProgress => ModAssetSyncProgress.Idle;

    /// <summary>Raised on the network thread when server-synced mod assets update or clear.</summary>
    event Action<SyncedServerModAssets>? ServerModAssetsChanged;

    /// <summary>Completes once the current server connection finishes verifying its mod asset manifest.</summary>
    Task<SyncedServerModAssets> WaitForServerModAssetsAsync(CancellationToken ct = default);
}
