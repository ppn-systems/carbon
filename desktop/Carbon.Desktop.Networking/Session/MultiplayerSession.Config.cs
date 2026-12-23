// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Combat.Statuses.Config;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Maps.Worlds;
using Carbon.Desktop.Abstractions.Configuration.Synced;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Server-authoritative gameplay config sync (ADR-014), delegated to <see cref="SessionConfigSync"/>. A verified catalog
/// is applied to the session's synced catalogs before it is published through <see cref="GameConfig"/>.
/// </summary>
public sealed partial class MultiplayerSession
{
    private readonly SessionConfigSync _config;
    private readonly SessionModAssetSync _modAssets;

    /// <summary>Raised on the network thread whenever a sync completes with a new verified config.</summary>
    public event Action<ConfigCatalog>? GameConfigChanged
    {
        add => _config.Changed += value;
        remove => _config.Changed -= value;
    }

    /// <inheritdoc/>
    public event Action<SyncedServerModAssets>? ServerModAssetsChanged
    {
        add => _modAssets.Changed += value;
        remove => _modAssets.Changed -= value;
    }

    /// <inheritdoc/>
    public ConfigCatalog? GameConfig => _config.GameConfig;

    /// <inheritdoc/>
    public SyncedServerModAssets ServerModAssets => _modAssets.Current;

    /// <inheritdoc/>
    public ModAssetSyncProgress ServerModAssetSyncProgress => _modAssets.Progress;

    /// <inheritdoc/>
    public ModAssetSyncProgress ModAssetSyncProgress => _modAssets.Progress;

    /// <inheritdoc/>
    public SyncedItemCatalog Items => _items;

    /// <inheritdoc/>
    public SyncedFoodCatalog Foods => _foods;

    /// <inheritdoc/>
    public SyncedProgressionConfig Progression => _progression;

    /// <inheritdoc/>
    public SyncedRaceCatalog Races => _races;

    /// <inheritdoc/>
    public SyncedSkillCatalog Skills => _skills;

    /// <inheritdoc/>
    public SyncedMonsterCatalog Monsters => _monsters;

    /// <summary>Waits until the config of the current server connection is verified.</summary>
    public Task<ConfigCatalog> WaitForGameConfigAsync(CancellationToken ct = default) => _config.WaitForGameConfigAsync(ct);

    /// <inheritdoc/>
    public Task<SyncedServerModAssets> WaitForServerModAssetsAsync(CancellationToken ct = default) => _modAssets.WaitForAssetsAsync(ct);

    private SessionConfigSync CreateConfigSync() =>
        new(_options.ConfigCacheDirectory, (version, names) => SessionConfigSync.OpenTcpStream(_connection.Tcp, version, names), this.ApplyConfigCatalog);

    private SessionModAssetSync CreateModAssetSync() =>
        new(_options.ServerAssetCacheDirectory, (version, paths) => SessionModAssetSync.OpenTcpStream(_connection.Tcp, version, paths));

    internal void ApplyConfigCatalog(ConfigCatalog catalog)
    {
        _ = _items.Apply(catalog);
        _ = _entityNames.Apply(catalog);
        _ = _foods.Apply(catalog);
        _ = _progression.Apply(catalog);
        if (SyncedStatusEffectCatalog.TryParse(catalog, out StatusEffectCatalog statusEffects))
        {
            _statusEffectDefinitions = statusEffects;
        }
        _ = _stamina.Config.Apply(catalog);
        _ = _races.Apply(catalog);
        _ = _monsters.Apply(catalog);
        _ = _skills.Apply(catalog);
        _ = _npcs.Apply(catalog);
        _ = _achievementCatalog.Apply(catalog);
        _ = _questCatalog.Apply(catalog);
        this.ApplyFestivals(catalog);
        _ = _structures.Apply(catalog);
        if (_farmingRules.Apply(catalog))
        {
            _farmPlots.Rules = _farmingRules.Current;
        }

        if (_waterRules.Apply(catalog) && _world.ChunkWorld is not null)
        {
            _world.ChunkWorld.WaterRules = _waterRules.Current;
        }

        if (catalog.TryGet("worlds", out ConfigCatalogEntry? worldsEntry))
        {
            this.TryUpdateWorldIds(worldsEntry.Utf8);
        }
    }

    private void TryUpdateWorldIds(ReadOnlyMemory<byte> utf8)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(utf8);
            if (!document.RootElement.TryGetProperty("worlds", out JsonElement worldsArray) ||
                worldsArray.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            List<string> ids = [];
            HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
            foreach (JsonElement element in worldsArray.EnumerateArray())
            {
                string? worldId = null;
                if (element.TryGetProperty("worldId", out JsonElement worldIdEl) && worldIdEl.ValueKind == JsonValueKind.String)
                {
                    worldId = worldIdEl.GetString();
                }
                else if (element.TryGetProperty("id", out JsonElement idEl) && idEl.ValueKind == JsonValueKind.String)
                {
                    worldId = idEl.GetString();
                }

                if (!string.IsNullOrWhiteSpace(worldId) && seen.Add(worldId))
                {
                    ids.Add(worldId);
                }
            }

            if (ids.Count > 0)
            {
                ids.Sort(StringComparer.OrdinalIgnoreCase);
                _knownWorldIds = [.. ids];
            }
        }
        catch (JsonException)
        {
            // Keep previous world id list on malformed synced document.
        }
        catch (KeyNotFoundException)
        {
            // Keep previous world id list on missing keys.
        }
    }

    private static string[] LoadEmbeddedWorldIds()
    {
        IReadOnlyList<WorldTemplate> templates = WorldTemplateCatalog.LoadEmbedded().All;
        List<string> ids = new(templates.Count);
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < templates.Count; i++)
        {
            string worldId = templates[i].WorldId;
            if (!string.IsNullOrWhiteSpace(worldId) && seen.Add(worldId))
            {
                ids.Add(worldId);
            }
        }

        ids.Sort(StringComparer.OrdinalIgnoreCase);
        return ids.Count == 0 ? [] : [.. ids];
    }
}
