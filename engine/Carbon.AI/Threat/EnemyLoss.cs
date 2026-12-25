// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.AI.Components;
using Carbon.AI.Navigation;
using Carbon.Simulation.ECS;

namespace Carbon.AI.Threat;

/// <summary>How an actor loses an enemy: who went down or left, who it is turned away from, or everyone at once.</summary>
public static class EnemyLoss
{
    /// <summary>
    /// Forgets <paramref name="gone"/>. An actor that was after them turns to the next in its table, and gives up the
    /// fight when nobody is left.
    /// </summary>
    public static void Forget(EntityRegistry entities, Entity actor, Entity gone)
    {
        ArgumentNullException.ThrowIfNull(entities);

        Entity next = Entity.Null;
        if (entities.GetAttachmentStore<ThreatTable>().TryGet(actor, out ThreatTable? threats))
        {
            threats.Remove(gone);
            next = threats.SelectHighestThreatTarget(entities);
        }

        if (!entities.HasComponent<AiBrainComponent>(actor))
        {
            return;
        }

        ref AiBrainComponent brain = ref entities.GetComponent<AiBrainComponent>(actor);
        if (brain.TargetEntity != gone)
        {
            return;
        }

        if (next.IsValid)
        {
            brain = brain.Chasing(next);
            return;
        }

        ClearPath(entities, actor);
        brain = brain.GoingHome();
    }

    /// <summary>Forgets <paramref name="gone"/>; an actor that was after them goes for <paramref name="instead"/>.</summary>
    public static void TurnAway(EntityRegistry entities, Entity actor, Entity gone, Entity instead)
    {
        ArgumentNullException.ThrowIfNull(entities);

        if (entities.GetAttachmentStore<ThreatTable>().TryGet(actor, out ThreatTable? threats))
        {
            threats.Remove(gone);
        }

        if (!entities.HasComponent<AiBrainComponent>(actor))
        {
            return;
        }

        ref AiBrainComponent brain = ref entities.GetComponent<AiBrainComponent>(actor);
        if (brain.TargetEntity == gone)
        {
            brain = brain.Targeting(instead);
        }
    }

    /// <summary>Empties the threat table of <paramref name="actor"/> and its path to whoever it was after.</summary>
    public static void ForgetAll(EntityRegistry entities, Entity actor)
    {
        ArgumentNullException.ThrowIfNull(entities);

        if (entities.GetAttachmentStore<ThreatTable>().TryGet(actor, out ThreatTable? threats))
        {
            threats.Clear();
        }

        ClearPath(entities, actor);
    }

    private static void ClearPath(EntityRegistry entities, Entity actor)
    {
        if (entities.GetAttachmentStore<PathWaypointBuffer>().TryGet(actor, out PathWaypointBuffer? path))
        {
            path.Clear();
        }
    }
}
