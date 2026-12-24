// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Combat.Statuses.Config;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// The synced gameplay tables as the interfaces expose them; <see cref="GameConfigSession"/> owns them (ADR-014).
/// </summary>
public sealed partial class MultiplayerSession
{
    /// <summary>Raised on the network thread whenever a sync completes with a new verified config.</summary>
    public event Action<ConfigCatalog>? GameConfigChanged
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

    /// <inheritdoc/>
    public Task<SyncedServerModAssets> WaitForServerModAssetsAsync(CancellationToken ct = default) => _gameData.ModAssets.WaitForAssetsAsync(ct);

    /// <summary>Applies a verified catalog; the config sync does it, and tests do it directly.</summary>
    internal void ApplyConfigCatalog(ConfigCatalog catalog) => _gameData.Apply(catalog);

    // The parts of a catalog that a feature of the session owns.
    private void ApplyFeatureConfig(ConfigCatalog catalog)
    {
        if (SyncedStatusEffectCatalog.TryParse(catalog, out StatusEffectCatalog statusEffects))
        {
            _statusEffectDefinitions = statusEffects;
        }

        _ = _stamina.Config.Apply(catalog);
        this.ApplyFestivals(catalog);
        if (_farmingRules.Apply(catalog))
        {
            _farmPlots.Rules = _farmingRules.Current;
        }

        if (_waterRules.Apply(catalog) && _world.ChunkWorld is not null)
        {
            _world.ChunkWorld.WaterRules = _waterRules.Current;
        }
    }
}
