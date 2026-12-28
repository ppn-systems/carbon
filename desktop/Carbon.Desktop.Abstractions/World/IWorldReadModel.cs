// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Abstractions.World.Quests;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>
/// Composite world query port composing focused ISP sub-views:
/// connection, character identity, NPC capabilities, terrain, combat, inventory, economy, and construction (CQRS / ISP).
/// Renderers and HUD widgets depend on this interface or a narrower sub-view. Its own members and views only read; a
/// feature it hands out (<see cref="Quests"/>, <c>Forge</c>, <c>Rift</c>) also carries that feature's requests, so a
/// window that asks for one gets that narrow interface and not the whole controller.
/// </summary>
public interface IWorldReadModel :
    IConnectionStatus,
    ICharacterProfile,
    INpcCapabilityLookup,
    IWorldTerrainView,
    IWorldCombatView,
    IWorldInventoryView,
    IWorldEconomyView,
    IWorldConstructionView,
    IWorldDyingMonsterView
{
    /// <summary>Gets live server resource-pack download progress when syncing assets.</summary>
    ModAssetSyncProgress ModAssetSyncProgress { get; }

    /// <summary>Gets the time the world has lived, which stands while a local world is paused (ADR-199).</summary>
    DateTimeOffset WorldNow => DateTimeOffset.UtcNow;

    /// <summary>Gets the guild tag drawn before a player's name (ADR-060), or empty.</summary>
    /// <param name="playerName">Character name.</param>
    /// <returns>The tag, or empty.</returns>
    string GetGuildTag(string playerName);

    /// <summary>Gets the season feature.</summary>
    Seasons.ISeasonSession Season { get; }

    /// <summary>Gets the quest feature.</summary>
    IQuestSession Quests { get; }

    /// <summary>Gets what waits for the frame to show it.</summary>
    ICombatEventFeed Events { get; }

    /// <summary>Gets the pet feature.</summary>
    IPetSession Pets { get; }

    /// <summary>Gets the codex feature.</summary>
    ICodexSession Codex { get; }

    /// <summary>Gets the bounty feature.</summary>
    IBountySession Bounties { get; }

    /// <summary>Gets the achievement feature.</summary>
    IAchievementSession Achievements { get; }
}
