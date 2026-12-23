// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Characters;
using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Simulation.ECS;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Actions;

/// <summary>World-side effects of a player action that belong to other parts of the world.</summary>
internal interface IPlayerActionContext
{
    /// <summary>Flags the character for saving.</summary>
    void MarkCharacterDirty(PlayerState state, bool inventoryChanged);

    /// <summary>Stands a resting player up.</summary>
    void Wake(PlayerState state);

    /// <summary>Starts a meal when the active slot holds food; returns whether the item was handled as food.</summary>
    bool TryBeginEating(PlayerState state, in ItemSlot activeSlot);

    /// <summary>Uses a placeable kit (places its blueprint).</summary>
    /// <summary>Gets the pause between one player's fireworks (<c>festival.json</c>, ADR-109 D5).</summary>
    float FireworkCooldownSeconds { get; }

    void UsePlaceable(PlayerState state, Vector2 attackerPos, ItemSlot activeSlot, ItemArchetype archetype);

    /// <summary>Recomputes the player's derived stats from level, gear and progression.</summary>
    void RecomputeDerivedStats(PlayerState state);

    /// <summary>Broadcasts the player's visible armor and held weapon to nearby players (after an item broke, ADR-035).</summary>
    void BroadcastEquipment(PlayerState state);

    /// <summary>Applies self-targeted status cleanses or buffs from an active player skill (ADR-048).</summary>
    /// <summary>A duel strike on the attacker's opponent (ADR-084); <see langword="true"/> when damage was dealt.</summary>
    bool StrikeOpponent(PlayerState state, PlayerState opponent, Vector2 origin, Vector2 aimDir, float damage, bool isCritical, float knockbackSpeed, bool weaponStrike, DamageKind kind);

    void ApplySkillSelfStatus(PlayerState state, SkillDefinition skill, in SkillSpec spec);

    /// <summary>Applies skill status procs (bleed, burn, poison, stun, slow) to struck monsters (ADR-048).</summary>
    void ApplySkillProcToMonsters(PlayerState state, SkillDefinition skill, in SkillSpec spec, ReadOnlySpan<Entity> targets);

    /// <summary>Queues a post-tick home recall for <paramref name="state"/> (for example via a recall scroll).</summary>
    bool TryRequestHomeRecall(PlayerState state);

    /// <summary>Starts a base defence battle beside a guard post (ADR-096); false leaves the war horn in the bag.</summary>
    bool TryStartDefence(PlayerState state) => false;

    /// <summary>Resets all allocated primary attributes and refunds 100% of spent Potential when consuming a respec elixir (ADR-081).</summary>
    bool TryResetAttributesFromConsumable(PlayerState state) => false;

    /// <summary>Offers the taming bait to a monster (ADR-104); returns whether <paramref name="itemId"/> was the bait.</summary>
    bool TryUseTamingTreat(PlayerState state, uint itemId) => false;

    /// <summary>Starts a treasure hunt when <paramref name="itemId"/> is a map (ADR-088); returns whether it was one.</summary>
    bool TryUseTreasureMap(PlayerState state, uint itemId) => false;

    /// <summary>Records an item discovery in the player's Codex (ADR-079).</summary>
    void RecordItemDiscovered(PlayerState state, uint itemId) { }

    /// <summary>Gets whether the player is on a boat, where nothing is attacked or cast (ADR-094 D3).</summary>
    bool IsAboard(PlayerState state);

    /// <summary>Gets whether the player is riding a mount, where nothing is attacked, cast or harvested (ADR-105 D3).</summary>
    bool IsRiding(PlayerState state);
}
