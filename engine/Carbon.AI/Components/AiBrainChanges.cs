// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Simulation.ECS;

namespace Carbon.AI.Components;

/// <summary>
/// The changes of mind of an <see cref="AiBrainComponent"/>, each named and each resetting what belongs to it, the same
/// way for every caller. Nobody else writes the state of a brain.
/// </summary>
public static class AiBrainChanges
{
    /// <summary>Goes after <paramref name="target"/>, with its way there and its patience counted afresh.</summary>
    public static AiBrainComponent Chasing(this AiBrainComponent brain, Entity target) =>
        brain with { State = AiState.Chase, TargetEntity = target, RepathCooldownTicks = 0, ChaseTicks = 0 };

    /// <summary>Is told that <paramref name="target"/> is who it is after now, and goes on doing what it does.</summary>
    public static AiBrainComponent Targeting(this AiBrainComponent brain, Entity target) => brain with { TargetEntity = target, RepathCooldownTicks = 0 };

    /// <summary>Has its target in reach: it stands and strikes.</summary>
    public static AiBrainComponent Striking(this AiBrainComponent brain) => brain with { State = AiState.Attack, ChaseTicks = 0 };

    /// <summary>Runs from its target for <paramref name="ticks"/> ticks, once in an engagement.</summary>
    public static AiBrainComponent Fleeing(this AiBrainComponent brain, uint ticks) =>
        brain with { State = AiState.Flee, FleeRemainingTicks = ticks, HasFled = true, ChaseTicks = 0 };

    /// <summary>
    /// Gives up the fight. It walks home; a marcher marches on instead, because walking home heals and, when stuck,
    /// moves the actor there. What stuck the fight says nothing about the way ahead: kept, the first step home would
    /// already count as stuck.
    /// </summary>
    public static AiBrainComponent GoingHome(this AiBrainComponent brain) => brain with
    {
        State = brain.Marches ? AiState.Idle : AiState.ReturnHome,
        TargetEntity = Entity.Null,
        RepathCooldownTicks = 0,
        ChaseTicks = 0,
        FleeRemainingTicks = 0,
        StuckTicks = 0,
        LastProgressPosition = default,
        UnstuckStrafeSign = 0,
    };

    /// <summary>Has arrived, at <paramref name="position"/>: the engagement is over and it may flee again in the next.</summary>
    public static AiBrainComponent AtHome(this AiBrainComponent brain, Vector2 position) => brain with
    {
        State = brain.PatrolRadius > 0f ? AiState.Patrol : AiState.Idle,
        TargetEntity = Entity.Null,
        RepathCooldownTicks = 0,
        ChaseTicks = 0,
        FleeRemainingTicks = 0,
        HasFled = false,
        StuckTicks = 0,
        LastProgressPosition = position,
        UnstuckStrafeSign = 0,
    };

    /// <summary>
    /// Marches on <paramref name="post"/> from now on (ADR-096): with nobody to fight it walks there, however far, and
    /// fights within <paramref name="leashRadius"/> of it.
    /// </summary>
    public static AiBrainComponent MarchingTo(this AiBrainComponent brain, Vector2 post, float leashRadius) => brain with
    {
        State = AiState.Idle,
        HomePosition = post,
        LeashRadius = leashRadius,
        PatrolRadius = 0f,
        Marches = true,
    };
}
