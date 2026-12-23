// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Abstractions.World.Codex;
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
    IWorldAchievementView
{
    /// <summary>Gets live server resource-pack download progress when syncing assets.</summary>
    ModAssetSyncProgress ModAssetSyncProgress => ModAssetSyncProgress.Idle;

    /// <inheritdoc/>
    NpcCapabilities INpcCapabilityLookup.GetNpcCapabilities(ushort archetypeId) => NpcCapabilities.None;

    /// <summary>Gets the guild tag drawn before a player's name (ADR-060), or empty.</summary>
    /// <param name="playerName">Character name.</param>
    /// <returns>The tag, or empty.</returns>
    string GetGuildTag(string playerName) => string.Empty;
}
