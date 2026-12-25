// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Networking.Configuration;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// The synced gameplay tables as the interfaces expose them; <see cref="GameConfigSession"/> owns them (ADR-014).
/// </summary>
public sealed partial class MultiplayerSession
{
    /// <summary>Raised on the network thread whenever a sync completes with a new verified config.</summary>
    internal event Action<ConfigCatalog>? GameConfigChanged
    {
        add => _gameData.Config.Changed += value;
        remove => _gameData.Config.Changed -= value;
    }

    /// <inheritdoc/>
    public event Action<SyncedServerModAssets>? ServerModAssetsChanged
    {
        add => _gameData.ModAssets.Changed += value;
        remove => _gameData.ModAssets.Changed -= value;
    }

    /// <inheritdoc/>
    public ConfigCatalog? GameConfig => _gameData.Config.GameConfig;

    /// <inheritdoc/>
    public SyncedServerModAssets ServerModAssets => _gameData.ModAssets.Current;

    /// <inheritdoc/>
    public ModAssetSyncProgress ServerModAssetSyncProgress => _gameData.ModAssets.Progress;

    /// <inheritdoc/>
    public ModAssetSyncProgress ModAssetSyncProgress => _gameData.ModAssets.Progress;

    /// <inheritdoc/>
    public SyncedItemCatalog Items => _gameData.Items;

    /// <inheritdoc/>
    public SyncedFoodCatalog Foods => _gameData.Foods;

    /// <inheritdoc/>
    public SyncedProgressionConfig Progression => _gameData.Progression;

    /// <inheritdoc/>
    public SyncedRaceCatalog Races => _gameData.Races;

    /// <inheritdoc/>
    public SyncedSkillCatalog Skills => _gameData.Skills;

    /// <inheritdoc/>
    public SyncedMonsterCatalog Monsters => _gameData.Monsters;

    /// <summary>Waits until the config of the current server connection is verified.</summary>
    public Task<ConfigCatalog> WaitForGameConfigAsync(CancellationToken ct = default) => _gameData.Config.WaitForGameConfigAsync(ct);
}
