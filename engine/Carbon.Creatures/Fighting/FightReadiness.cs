// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.AI.Components;
using Carbon.Combat.Attacks;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Creatures.Fighting;

/// <summary>
/// Whether a monster may act in a fight this tick: not stunned, alive, not busy with an attack, and fighting a target it
/// can still strike. An attack it may not go on with is interrupted here.
/// </summary>
internal sealed class FightReadiness
{
    private readonly AttackSystem _attacks;

    public FightReadiness(AttackSystem attacks) => _attacks = attacks;

    public bool MayAct(
        WorldSimulation world,
        Entity monster,
        in AiBrainComponent brain,
        in AttackStateComponent attack,
        in FighterCondition condition)
    {
        if (condition.IsStunned)
        {
            if (attack.IsBusy)
            {
                _ = _attacks.Cancel(world, monster);
            }

            world.SetLinearVelocity(monster, Vector2.Zero);
            return false;
        }

        if (attack.IsBusy)
        {
            if (condition.IsDead || brain.State is AiState.ReturnHome or AiState.Idle or AiState.Patrol or AiState.Flee or AiState.Hidden)
            {
                _ = _attacks.Cancel(world, monster);
            }

            return false;
        }

        return !condition.IsDead && brain.State == AiState.Attack && IsTargetable(world.Entities, brain.TargetEntity);
    }

    private static bool IsTargetable(EntityRegistry entities, Entity target) =>
        target.IsValid &&
        entities.IsAlive(target) &&
        entities.HasTransform(target) &&
        (!entities.HasHealth(target) || !entities.GetHealth(target).IsDead);
}
