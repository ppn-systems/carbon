// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Text.Json;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Config.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Worlds;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Configuration;

/// <summary>
/// The gameplay tables and mod assets of the current server (ADR-014): downloads them, applies a verified catalog to the
/// synced catalogs and then publishes it.
/// </summary>
internal sealed class GameConfigSession : SessionFeature
{
    private volatile string[] _knownWorldIds = LoadEmbeddedWorldIds();
    private readonly Action<ConfigCatalog> _applyToFeatures;

    /// <summary>Initializes the catalogs and the two syncs.</summary>
    /// <param name="options">Client runtime options, for the cache directories.</param>
    /// <param name="connection">The connection the downloads run over.</param>
    /// <param name="applyToFeatures">Applies the parts of a new catalog that a feature owns, before it is published.</param>
    public GameConfigSession(DesktopOptions options, ServerConnection connection, Action<ConfigCatalog> applyToFeatures)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(connection);
        _applyToFeatures = applyToFeatures ?? throw new ArgumentNullException(nameof(applyToFeatures));
        this.EntityNames = new EntityNameKeys(this.Items);
        this.Config = new SessionConfigSync(
            options.ConfigCacheDirectory, (version, names) => SessionConfigSync.OpenTcpStream(connection.Tcp, version, names), this.Apply);
        this.ModAssets = new SessionModAssetSync(
            options.ServerAssetCacheDirectory, (version, paths) => SessionModAssetSync.OpenTcpStream(connection.Tcp, version, paths));
    }

    /// <summary>Gets the sync of the gameplay tables.</summary>
    public SessionConfigSync Config { get; }

    /// <summary>Gets the sync of the server's mod assets.</summary>
    public SessionModAssetSync ModAssets { get; }

    /// <summary>Gets the item tables.</summary>
    public SyncedItemCatalog Items { get; } = new();

    /// <summary>Gets the food tables.</summary>
    public SyncedFoodCatalog Foods { get; } = new();

    /// <summary>Gets the progression tables.</summary>
    public SyncedProgressionConfig Progression { get; } = new();

    /// <summary>Gets the races.</summary>
    public SyncedRaceCatalog Races { get; } = new();

    /// <summary>Gets the skills.</summary>
    public SyncedSkillCatalog Skills { get; } = new();

    /// <summary>Gets the monsters.</summary>
    public SyncedMonsterCatalog Monsters { get; } = new();

    /// <summary>Gets the NPCs.</summary>
    public SyncedNpcCatalog Npcs { get; } = new();

    /// <summary>Gets the achievements.</summary>
    public SyncedAchievementCatalog Achievements { get; } = new();

    /// <summary>Gets the quest chain.</summary>
    public SyncedQuestCatalog Quests { get; } = new();

    /// <summary>Gets the structures.</summary>
    public SyncedStructureCatalog Structures { get; } = new();

    /// <summary>Gets the name keys of replicated entities.</summary>
    public EntityNameKeys EntityNames { get; }

    /// <summary>Gets the world ids a portal can lead to.</summary>
    public IReadOnlyList<string> KnownWorldIds => _knownWorldIds;

    /// <summary>Applies a verified catalog to every synced catalog.</summary>
    public void Apply(ConfigCatalog catalog)
    {
        _ = this.Items.Apply(catalog);
        _ = this.EntityNames.Apply(catalog);
        _ = this.Foods.Apply(catalog);
        _ = this.Progression.Apply(catalog);
        _ = this.Races.Apply(catalog);
        _ = this.Monsters.Apply(catalog);
        _ = this.Skills.Apply(catalog);
        _ = this.Npcs.Apply(catalog);
        _ = this.Achievements.Apply(catalog);
        _ = this.Quests.Apply(catalog);
        _ = this.Structures.Apply(catalog);
        _applyToFeatures(catalog);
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

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        this.Config.ResetForNewConnection();
        this.ModAssets.ResetForNewConnection();
        subscriptions.Add(tcp.On<ConfigManifest>(this.Config.OnConfigManifest));
        subscriptions.Add(tcp.On<ModAssetManifest>(this.ModAssets.OnAssetManifest));
    }

    /// <inheritdoc/>
    public override void OnWorldLeft() => this.ModAssets.ClearSessionAssets();
}
