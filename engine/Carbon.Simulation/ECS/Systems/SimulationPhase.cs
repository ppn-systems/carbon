// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Simulation.ECS.Systems;

/// <summary>
/// Execution stage inside a single fixed simulation tick.
/// </summary>
public enum SimulationPhase : byte
{
    /// <summary>Runs after command draining and before movement integration.</summary>
    PreUpdate = 0,

    /// <summary>Runs immediately after kinematic movement integration.</summary>
    Movement = 1,

    /// <summary>Runs immediately after entity-to-entity collision and trigger resolution.</summary>
    Physics = 2,

    /// <summary>Runs at the end of the fixed tick.</summary>
    PostUpdate = 3
}
