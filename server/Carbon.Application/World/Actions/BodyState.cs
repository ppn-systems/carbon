// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Steps;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Actions;

/// <summary>Whether a player's body can act: it is in the world, and whether something carries it.</summary>
internal sealed class BodyState(WorldSimulation simulation, PlayerVehicles vehicles)
{
    private readonly WorldSimulation _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
    private readonly PlayerVehicles _vehicles = vehicles ?? throw new ArgumentNullException(nameof(vehicles));

    public bool IsInWorld(PlayerState state) =>
        _simulation.Entities.IsAlive(state.Entity) && _simulation.Entities.HasTransform(state.Entity);

    /// <summary>Gets whether a boat (ADR-094 D3) or a mount (ADR-105 D3) carries the player, who then attacks and casts nothing.</summary>
    public bool IsCarried(PlayerState state) => _vehicles.IsAboard(state) || _vehicles.IsRiding(state);
}
