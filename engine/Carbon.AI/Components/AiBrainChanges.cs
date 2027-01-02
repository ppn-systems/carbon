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
    /// <summary>
    /// Goes after <paramref name="target"/>, with its way there and its patience counted afresh. One that is still
    /// arriving or still hidden only takes note of it: nothing cuts an arrival short (ADR-134), and a hidden one shows itself
    /// first.
    /// </summary>
    public static AiBrainComponent Chasing(this AiBrainComponent brain, Entity target) => brain.State is AiState.Arriving or AiState.Hidden
        ? brain.Targeting(target)
        : brain with { State = AiState.Chase, TargetEntity = target, RepathCooldownTicks = 0, ChaseTicks = 0 };

    /// <summary>Lies down where it is and hides: nobody is its enemy any more.</summary>
    public static AiBrainComponent Hiding(this AiBrainComponent brain) =>
        brain with { State = AiState.Hidden, TargetEntity = Entity.Null, ArrivalTicks = 0 };

    /// <summary>Begins to show itself to <paramref name="target"/>, which takes <paramref name="ticks"/> ticks.</summary>
    public static AiBrainComponent Emerging(this AiBrainComponent brain, Entity target, uint ticks) =>
        brain with { TargetEntity = target, ArrivalTicks = ticks, RepathCooldownTicks = 0 };

    /// <summary>Has shown itself: it goes after its target, or stands if that one is gone.</summary>
    public static AiBrainComponent Emerged(this AiBrainComponent brain)
    {
        AiBrainComponent up = brain with { State = AiState.Idle, ArrivalTicks = 0 };
        return up.TargetEntity.IsValid ? up.Chasing(up.TargetEntity) : up;
    }

    /// <summary>Whether it still lies hidden and shows nothing of itself.</summary>
    public static bool IsLyingHidden(this AiBrainComponent brain) => brain.State == AiState.Hidden && brain.ArrivalTicks == 0;

    /// <summary>Comes into the world in sight: it arrives for <paramref name="ticks"/> ticks before it does anything else.</summary>
    public static AiBrainComponent Arriving(this AiBrainComponent brain, uint ticks) =>
        brain with { State = AiState.Arriving, ArrivalTicks = ticks };

    /// <summary>Has arrived in the world: goes after whoever it took note of, or takes up what it was born for.</summary>
    public static AiBrainComponent Arrived(this AiBrainComponent brain)
    {
        AiBrainComponent born = brain with { State = brain.BornState(), ArrivalTicks = 0 };
        return born.TargetEntity.IsValid ? born.Chasing(born.TargetEntity) : born;
    }

    /// <summary>The state an actor with nobody to fight is born in.</summary>
    public static AiState BornState(this AiBrainComponent brain) => brain.PatrolRadius > 0f ? AiState.Patrol : AiState.Idle;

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
    /// already count as stuck. One that is still arriving has no fight to give up: it only forgets whom it took note of.
    /// </summary>
    public static AiBrainComponent GoingHome(this AiBrainComponent brain) => brain.State is AiState.Arriving or AiState.Hidden
        ? brain.Targeting(Entity.Null)
        : brain with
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
        State = brain.BornState(),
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
