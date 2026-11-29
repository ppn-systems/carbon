// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.Clock;
using Carbon.Simulation.World;

namespace Carbon.Simulation.ECS.Systems;

/// <summary>
/// Contract for custom modular simulation systems registered on <see cref="WorldSimulation"/>.
/// </summary>
public interface ISimulationSystem
{
    /// <summary>
    /// Gets the fixed-tick execution phase in which this system runs.
    /// </summary>
    SimulationPhase Phase { get; }

    /// <summary>
    /// Executes the system logic for one deterministic fixed simulation tick.
    /// </summary>
    /// <param name="world">The owning world simulation.</param>
    /// <param name="tick">Contextual timing parameters for the current tick.</param>
    void Update(WorldSimulation world, FixedTickArgs tick);
}
