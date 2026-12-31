// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Networking.Configuration;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// The synced gameplay tables as the interfaces expose them; <see cref="GameConfigSession"/> owns them (ADR-014).
/// </summary>
public sealed partial class MultiplayerSession
{
    /// <inheritdoc/>
    public event Action<SyncedServerModAssets>? ServerModAssetsChanged
    {
        add => _parts.Core.GameData.ModAssets.Changed += value;
        remove => _parts.Core.GameData.ModAssets.Changed -= value;
    }

    /// <inheritdoc/>
    public ConfigCatalog? GameConfig => _parts.Core.GameData.Config.GameConfig;

    /// <inheritdoc/>
    public SyncedServerModAssets ServerModAssets => _parts.Core.GameData.ModAssets.Current;

    /// <inheritdoc/>
    public ModAssetSyncProgress ModAssetSyncProgress => _parts.Core.GameData.ModAssets.Progress;

    /// <inheritdoc/>
    public SyncedItemCatalog Items => _parts.Core.GameData.Items;

    /// <inheritdoc/>
    public SyncedFoodCatalog Foods => _parts.Core.GameData.Foods;

    /// <inheritdoc/>
    public SyncedProgressionConfig Progression => _parts.Core.GameData.Progression;

    /// <inheritdoc/>
    public SyncedRaceCatalog Races => _parts.Core.GameData.Races;

    /// <inheritdoc/>
    public SyncedSkillCatalog Skills => _parts.Core.GameData.Skills;

    /// <inheritdoc/>
    public SyncedMonsterCatalog Monsters => _parts.Core.GameData.Monsters;

    /// <summary>Waits until the config of the current server connection is verified.</summary>
    public Task<ConfigCatalog> WaitForGameConfigAsync(CancellationToken ct = default) => _parts.Core.GameData.Config.WaitForGameConfigAsync(ct);
}
