// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Simulation.ECS;

namespace Carbon.Simulation.World;

/// <summary>
/// Thread-safe value command enqueued from network handlers or input threads and consumed sequentially on the
/// authoritative <see cref="WorldSimulation"/> tick thread.
/// </summary>
/// <param name="Kind">The command type.</param>
/// <param name="Entity">The target entity handle.</param>
/// <param name="Vector">Direction or target position depending on <see cref="Kind"/>.</param>
/// <param name="BaseSpeed">Base movement speed in world units per second (used by <see cref="SimulationCommandKind.SetMoveInput"/>).</param>
/// <param name="ClientTick">Optional client tick number associated with the command.</param>
/// <param name="Jump">True when a jump was requested alongside movement input.</param>
/// <param name="HullSpeed">Speed multiplier of the held boat (ADR-094); <c>0</c> without one.</param>
public readonly record struct SimulationCommand(
    SimulationCommandKind Kind,
    Entity Entity,
    Vector2 Vector,
    float BaseSpeed = 0f,
    uint ClientTick = 0,
    bool Jump = false,
    float HullSpeed = 0f)
{
    /// <summary>Creates a directional movement input command scaled by terrain speed during tick processing.</summary>
    public static SimulationCommand MoveInput(
        Entity entity,
        Vector2 direction,
        float baseSpeed,
        uint clientTick = 0,
        bool jump = false,
        float hullSpeed = 0f) =>
        new(SimulationCommandKind.SetMoveInput, entity, direction, baseSpeed, clientTick, jump, hullSpeed);

    /// <summary>Creates an immediate position teleport command.</summary>
    public static SimulationCommand Teleport(Entity entity, Vector2 position) =>
        new(SimulationCommandKind.Teleport, entity, position);
}
