// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.AI.Threat;

/// <summary>How an actor takes a blow it survived: whom it holds it against, whether it turns on them, and who hears it.</summary>
public static class BlowResponse
{
    private const float ThreatPerDamage = 2f;
    private const float HelpThreatPerDamage = 0.8f;

    /// <summary>An actor walking home turns round only this far within its leash, as a share of it.</summary>
    private const float TurnBackLeashShare = 0.85f;

    /// <summary>Tells <paramref name="victim"/> that <paramref name="attacker"/> took <paramref name="damage"/> from it.</summary>
    /// <param name="world">World simulation.</param>
    /// <param name="victim">The actor struck.</param>
    /// <param name="attacker">Who struck it.</param>
    /// <param name="damage">What the blow took.</param>
    /// <param name="actorLayers">Who hears a victim without a pack.</param>
    /// <param name="scratch">Caller-owned scratch buffer for the overlap query of the call for help.</param>
    public static void Struck(WorldSimulation world, Entity victim, Entity attacker, float damage, uint actorLayers, Span<Entity> scratch)
    {
        ArgumentNullException.ThrowIfNull(world);

        EntityRegistry entities = world.Entities;
        entities.GetAttachmentStore<ThreatTable>().GetOrAdd(victim, static () => new ThreatTable()).AddThreat(attacker, damage * ThreatPerDamage);
        Vector2 position = entities.GetTransform(victim).Position;
        if (entities.HasComponent<AiBrainComponent>(victim))
        {
            Turn(ref entities.GetComponent<AiBrainComponent>(victim), position, attacker);
        }

        float help = damage * HelpThreatPerDamage;
        _ = HelpCall.HasPack(entities, victim)
            ? HelpCall.ToPack(world, victim, position, attacker, help, 1f, scratch)
            : HelpCall.ToAnyoneNear(world, victim, position, attacker, help, actorLayers, scratch);
    }

    private static void Turn(ref AiBrainComponent brain, Vector2 position, Entity attacker)
    {
        switch (brain.State)
        {
            case AiState.Idle:
            case AiState.Patrol:
                brain = brain.Chasing(attacker);
                break;

            // One that stalked turns and fights where it was struck: that spot is what it is tied to now.
            case AiState.Stalk:
                brain = brain.Chasing(attacker) with { HomePosition = position };
                break;

            case AiState.ReturnHome:
                float reach = brain.LeashRadius * TurnBackLeashShare;
                if (Vector2.DistanceSquared(position, brain.HomePosition) <= reach * reach)
                {
                    brain = brain.Chasing(attacker);
                }

                break;

            case AiState.Chase:
            case AiState.Attack:
            case AiState.Arriving:
            case AiState.Hidden:
                if (!brain.TargetEntity.IsValid)
                {
                    brain = brain.Targeting(attacker);
                }

                break;

            case AiState.Flee:
            default:
                break;
        }
    }
}
