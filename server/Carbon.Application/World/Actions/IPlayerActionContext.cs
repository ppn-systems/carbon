// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Progression.Characters;
using System;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Simulation.ECS;
using Carbon.Progression.Skills;

namespace Carbon.Application.World.Actions;

/// <summary>World-side effects of a player action that belong to other parts of the world.</summary>
internal interface IPlayerActionContext : ICharacterChanges
{
    /// <summary>Stands a resting player up.</summary>
    void Wake(PlayerState state);

    /// <summary>Ends the protection of a player who acts (ADR-124 D3).</summary>
    void EndProtection(PlayerState state);

    /// <summary>Uses a placeable kit or a sapling on the aimed tile; returns whether anything was put down.</summary>
    bool UsePlaceable(PlayerState state, Vector2 attackerPos, ItemSlot activeSlot, ItemArchetype archetype);

    /// <summary>Applies self-targeted status cleanses or buffs from an active player skill (ADR-048).</summary>
    /// <summary>A duel strike on the attacker's opponent (ADR-084); <see langword="true"/> when damage was dealt.</summary>
    bool StrikeOpponent(PlayerState state, PlayerState opponent, Vector2 origin, Vector2 aimDir, float damage, bool isCritical, float knockbackSpeed, bool weaponStrike, DamageKind kind);

    void ApplySkillSelfStatus(PlayerState state, SkillDefinition skill, in SkillSpec spec);

    /// <summary>Applies skill status procs (bleed, burn, poison, stun, slow) to struck monsters (ADR-048).</summary>
    void ApplySkillProcToMonsters(PlayerState state, SkillDefinition skill, in SkillSpec spec, ReadOnlySpan<Entity> targets);

    /// <summary>Gets whether the player is on a boat, where nothing is attacked or cast (ADR-094 D3).</summary>
    bool IsAboard(PlayerState state);

    /// <summary>Gets whether the player is riding a mount, where nothing is attacked, cast or harvested (ADR-105 D3).</summary>
    bool IsRiding(PlayerState state);
}
