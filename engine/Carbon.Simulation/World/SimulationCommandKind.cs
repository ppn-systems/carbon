// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Simulation.World;

/// <summary>
/// Identifies the operation carried by a <see cref="SimulationCommand"/> queued for execution on the next fixed tick.
/// </summary>
public enum SimulationCommandKind : byte
{
    /// <summary>No operation.</summary>
    None = 0,

    /// <summary>Applies directional movement input scaled by terrain speed multiplier.</summary>
    SetMoveInput = 1,

    /// <summary>Directly assigns an entity's linear velocity vector.</summary>
    SetVelocity = 2,

    /// <summary>Teleports an entity directly to a target world position and updates spatial partitioning.</summary>
    Teleport = 3,

    /// <summary>Despawns an entity from the simulation world.</summary>
    Despawn = 4
}
