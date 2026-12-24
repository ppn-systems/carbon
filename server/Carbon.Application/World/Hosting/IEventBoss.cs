// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Hosting;

/// <summary>Tells whether a monster is the event boss, which only the boss rules may touch. Call under the world lock.</summary>
internal interface IEventBoss
{
    bool IsEventBoss(Entity monster);
}
