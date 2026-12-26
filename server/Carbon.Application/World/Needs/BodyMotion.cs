// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Needs;

/// <summary>Whether a player's body moved in the last tick, which drives needs activity and stamina regeneration.</summary>
internal static class BodyMotion
{
    public static bool IsMoving(WorldSimulation simulation, PlayerState state) =>
        simulation.Entities.HasVelocity(state.Entity) && simulation.Entities.GetVelocity(state.Entity).Linear.LengthSquared() > 1f;
}
