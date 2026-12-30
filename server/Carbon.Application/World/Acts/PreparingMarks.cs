// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Replication.Visibility;
using Carbon.Simulation.ECS;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Acts;

/// <summary>Marks a preparing body, so that everybody sees it (ADR-187 D5).</summary>
internal sealed class PreparingMarks(WorldSimulation simulation)
{
    /// <summary>Puts the mark on the body or takes it off.</summary>
    public void Set(Entity entity, bool preparing)
    {
        if (!simulation.Entities.IsAlive(entity))
        {
            return;
        }

        PreparingMark mark = simulation.Entities.GetAttachmentStore<PreparingMark>().GetOrAdd(entity, static () => new PreparingMark());
        if (mark.IsOn != preparing)
        {
            mark.IsOn = preparing;
            simulation.MarkDirty(entity, EntityDirtyMask.Custom);
        }
    }
}
