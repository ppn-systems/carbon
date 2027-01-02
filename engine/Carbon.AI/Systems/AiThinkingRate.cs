// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.AI.Threat;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;

namespace Carbon.AI.Systems;

/// <summary>
/// How often an actor thinks (ADR-112). One with <see cref="AiBrainComponent.SlowsWhenUnwatched"/> and no watcher near,
/// no target, no threat, full health and nothing to march or return to thinks every
/// <see cref="UnwatchedIntervalTicks"/> ticks; every other actor on every tick.
/// </summary>
public sealed class AiThinkingRate
{
    /// <summary>An unwatched actor that may slow down thinks once in this many ticks (ADR-112 D2).</summary>
    public const int UnwatchedIntervalTicks = 4;

    private readonly AiWatchers _watchers = new();

    /// <summary>Forgets the watchers of the last tick.</summary>
    public void ClearWatchers() => _watchers.Clear();

    /// <summary>Adds the position of someone who can see actors, such as a living player.</summary>
    public void AddWatcher(Vector2 position) => _watchers.Add(position);

    /// <summary>
    /// Gets how many ticks of time the actor's mind takes up on tick <paramref name="tickIndex"/>: 0 when it sits this
    /// one out. Read from this tick's state alone, so the rate changes in the tick someone comes near or the actor is hurt.
    /// </summary>
    /// <param name="entities">Entity manager.</param>
    /// <param name="actor">The actor.</param>
    /// <param name="brain">Its mind.</param>
    /// <param name="watchRadius">How near a watcher must stand for every tick; zero keeps everyone on every tick.</param>
    /// <param name="tickIndex">The tick.</param>
    public uint TicksDue(EntityRegistry entities, Entity actor, in AiBrainComponent brain, float watchRadius, ulong tickIndex)
    {
        ArgumentNullException.ThrowIfNull(entities);
        if (!this.MayThinkLessOften(entities, actor, in brain, watchRadius))
        {
            return 1;
        }

        // Actors take turns by entity id, so each tick runs about the same number of them.
        return (tickIndex + (ulong)actor.Id) % UnwatchedIntervalTicks == 0 ? UnwatchedIntervalTicks : 0U;
    }

    private bool MayThinkLessOften(EntityRegistry entities, Entity actor, in AiBrainComponent brain, float watchRadius)
    {
        if (watchRadius <= 0f ||
            !brain.SlowsWhenUnwatched ||
            brain.Marches ||
            brain.State is not (AiState.Idle or AiState.Patrol or AiState.Hidden) ||
            (brain.State == AiState.Hidden && brain.ArrivalTicks > 0) ||
            brain.TargetEntity.IsValid ||
            (entities.GetAttachmentStore<ThreatTable>().TryGet(actor, out ThreatTable? threats) && threats.Count > 0))
        {
            return false;
        }

        if (entities.HasHealth(actor))
        {
            HealthComponent health = entities.GetHealth(actor);
            if (health.Current < health.Max)
            {
                return false;
            }
        }

        return !_watchers.AnyWithin(entities.GetTransform(actor).Position, watchRadius);
    }
}
