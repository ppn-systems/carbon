// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Farming;

/// <summary>Who may put a hand to a tile now. Call under the world lock.</summary>
internal sealed class HandReach
{
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly BagLocks _bags;
    private readonly PlayerVehicles _vehicles;
    private readonly ConstructionService _construction;
    private readonly float _tileSize;

    public HandReach(
        PlayerRegistry players, WorldSimulation simulation, BagLocks bags, PlayerVehicles vehicles, ConstructionService construction, float tileSize)
    {
        _players = players;
        _simulation = simulation;
        _bags = bags;
        _vehicles = vehicles;
        _construction = construction;
        _tileSize = tileSize;
    }

    public OpStatus Check(ulong connectionId, int tileX, int tileY, out PlayerState state)
    {
        if (!_players.TryGetByConnection(connectionId, out state!) ||
            state.IsDead || _bags.IsBagLocked(connectionId) || !_simulation.Entities.HasTransform(state.Entity))
        {
            return OpStatus.Forbidden;
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        int reach = _construction.Catalog.Rules.BuilderReachTiles;
        if (Math.Abs((long)tileX - (int)MathF.Floor(position.X / _tileSize)) > reach ||
            Math.Abs((long)tileY - (int)MathF.Floor(position.Y / _tileSize)) > reach)
        {
            return OpStatus.OutOfRange;
        }

        return _vehicles.IsRiding(state) ? OpStatus.Invalid : OpStatus.Ok; // ADR-105 D3: no work from the saddle.
    }
}
