// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Replication.Visibility;

/// <summary>
/// What is to be said of bodies in a tick: one row for each, built once and shared by all observers. A body is told in the
/// tick it changed and, so that a lost batch does not keep the old word standing, again when
/// <see cref="RepeatTimetable"/> says so (ADR-169). A repetition is no change: it sets no dirty flag.
/// Called only under the world lock; reuses its storage, so the steady state does not allocate.
/// </summary>
internal sealed class TickChanges(WorldSimulation simulation, EntityPicture picture)
{
    private const int InitialSlots = 1024;

    // What was found out about a body in the tick an answer was given in.
    private enum News : byte
    {
        None,
        Repetition,
        Change
    }

    // The last answer for the body of each entity slot. Every observer that sees a body asks for it, so most questions of a
    // tick are answered from here; an answer of an earlier tick, or for the slot's earlier body, counts for nothing.
    private Answer[] _answers = new Answer[InitialSlots];

    // Never zero, so an answer that was never given is of no tick.
    private ulong _tick = 1UL;

    private readonly RepeatTimetable _repeats = new();

    /// <summary>Takes note of the change of <paramref name="entity"/>, if it changed, so that it is said again.</summary>
    public void Note(Entity entity)
    {
        if (simulation.GetDirtyFlags(entity) != EntityDirtyMask.None)
        {
            _repeats.NoteChange(entity);
        }
    }

    /// <summary>Gets whether something is to be said of <paramref name="entity"/> in this tick.</summary>
    public bool HasNews(Entity entity) =>
        simulation.GetDirtyFlags(entity) != EntityDirtyMask.None || _repeats.IsDue(entity);

    /// <summary>Gets the row of a body to be told of in this tick, as it is now; <see langword="false"/> for any other.</summary>
    public bool TryGetRow(Entity entity, ulong networkId, out EntityDeltaEntry row)
    {
        if (entity.Id >= _answers.Length)
        {
            Array.Resize(ref _answers, Math.Max(entity.Id + 1, _answers.Length * 2));
        }

        ref Answer answer = ref _answers[entity.Id];

        // A row built to repeat a body is the old word once the body changes, and so is silence: both are looked into again
        // for who asks next.
        if (answer.Tick == _tick && answer.Entity == entity &&
            (answer.News == News.Change || simulation.GetDirtyFlags(entity) == EntityDirtyMask.None))
        {
            row = answer.Row;
            return answer.News != News.None;
        }

        this.Note(entity);
        if (!this.HasNews(entity))
        {
            row = default;
            answer = new Answer(_tick, entity, News.None, row);
            return false;
        }

        Vector2 pos = simulation.Entities.GetTransform(entity).Position;
        Vector2 vel = simulation.Entities.HasVelocity(entity)
            ? simulation.Entities.GetVelocity(entity).Linear
            : Vector2.Zero;
        float hp = simulation.Entities.HasHealth(entity)
            ? simulation.Entities.GetHealth(entity).Current
            : 100f;
        float jumpHeight = simulation.Entities.TryGetComponent(entity, out JumpComponent jump)
            ? jump.VisualHeight
            : 0f;
        row = new EntityDeltaEntry(networkId, pos.X, pos.Y, vel.X, vel.Y, hp, jumpHeight, picture.VisualEffectsOf(entity));
        answer = new Answer(_tick, entity, simulation.GetDirtyFlags(entity) != EntityDirtyMask.None ? News.Change : News.Repetition, row);
        return true;
    }

    /// <summary>Ends the tick once all observers were replicated: clears the dirty flags and forgets the rows.</summary>
    public void ClearDirtyFlags()
    {
        _repeats.NextTick();
        _tick++;
        simulation.ClearAllDirtyFlags();
    }

    private readonly record struct Answer(ulong Tick, Entity Entity, News News, EntityDeltaEntry Row);
}
