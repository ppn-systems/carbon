// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Replication.Visibility;

/// <summary>
/// When a body that changed is told once more: <see cref="FirstRepeat"/> and <see cref="LastRepeat"/> ticks after its last
/// change (ADR-169). Reuses its storage, so the steady state does not allocate.
/// </summary>
internal sealed class RepeatTimetable
{
    /// <summary>Ticks after its last change at which a body is told a second time.</summary>
    private const uint FirstRepeat = 3;

    /// <summary>Ticks after its last change at which a body is told for the last time.</summary>
    private const uint LastRepeat = 15;

    // The tick of the last change of each body still owed a repetition.
    private readonly Dictionary<Entity, uint> _changedAt = new(64);
    private uint _tick;

    /// <summary>Takes note that <paramref name="entity"/> changed in this tick.</summary>
    public void NoteChange(Entity entity) => _changedAt[entity] = _tick;

    /// <summary>Gets whether <paramref name="entity"/> is owed a repetition in this tick.</summary>
    public bool IsDue(Entity entity) =>
        _changedAt.TryGetValue(entity, out uint at) && _tick - at is FirstRepeat or LastRepeat;

    /// <summary>Moves to the next tick and forgets the bodies that are owed nothing more.</summary>
    public void NextTick()
    {
        foreach ((Entity entity, uint at) in _changedAt)
        {
            if (_tick - at >= LastRepeat)
            {
                _ = _changedAt.Remove(entity);
            }
        }

        _tick++;
    }
}
