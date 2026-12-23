// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Strictly read-only composite world query port composing focused ISP sub-views:
/// connection, character identity, NPC capabilities, terrain, combat, inventory, economy, and construction (CQRS / ISP).
/// Renderers and HUD widgets depend on this interface or a narrower sub-view and cannot mutate network or gameplay state.
/// </summary>
public interface IWorldReadModel :
    IConnectionStatus,
    ICharacterProfile,
    INpcCapabilityLookup,
    IWorldTerrainView,
    IWorldCombatView,
    ICombatEventFeed,
    IWorldInventoryView,
    IWorldEconomyView,
    IWorldConstructionView,
    IWorldDyingMonsterView,
    IWorldBountyView,
    IWorldCodexView,
    IWorldPetView,
    IWorldQuestView,
    IWorldAchievementView
{
    /// <summary>Gets live server resource-pack download progress when syncing assets.</summary>
    ModAssetSyncProgress ModAssetSyncProgress => ModAssetSyncProgress.Idle;

    /// <inheritdoc/>
    /// <summary>Gets the seasonal event the server last told (ADR-109).</summary>
    Seasons.SeasonView Season => default;

    /// <summary>Gets the synced festival goods.</summary>
    Carbon.Economy.Seasons.FestivalCatalog Festivals => Carbon.Economy.Seasons.FestivalCatalog.Embedded;

    /// <summary>Copies the fireworks still on screen and returns how many.</summary>
    int CopyFireworks(System.Span<Seasons.FireworkView> destination) => 0;

    NpcCapabilities INpcCapabilityLookup.GetNpcCapabilities(ushort archetypeId) => NpcCapabilities.None;

    /// <summary>Gets the guild tag drawn before a player's name (ADR-060), or empty.</summary>
    /// <param name="playerName">Character name.</param>
    /// <returns>The tag, or empty.</returns>
    string GetGuildTag(string playerName) => string.Empty;
}
