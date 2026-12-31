// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Players.Steps;
using Carbon.Contracts.Common;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Farming.Harvesting;

/// <summary>Who may put a hand to a tile now. Call under the world lock.</summary>
internal sealed class HandReach
{
    private readonly LivingPlayers _living;
    private readonly BagLocks _bags;
    private readonly PlayerVehicles _vehicles;
    private readonly StructureCatalog _catalog;
    private readonly float _tileSize;
    private readonly HandRule _hand;

    public HandReach(
        LivingPlayers living, BagLocks bags, PlayerVehicles vehicles, StructureCatalog catalog, float tileSize, HandRule hand)
    {
        _living = living;
        _bags = bags;
        _vehicles = vehicles;
        _catalog = catalog;
        _tileSize = tileSize;
        _hand = hand;
    }

    // How far from the hero a plot is worked.
    private ThingReach Plot => new(_catalog.Rules.BuilderReachTiles, ReachMeasure.TileSquare);

    /// <summary>Gets whether nothing stands between the player and the plot on the tile (ADR-174).</summary>
    public bool Touches(ulong connectionId, int tileX, int tileY) =>
        _living.TryGet(connectionId, out _, out Vector2 position) &&
        _hand.ReachesTile(position, tileX, tileY, this.Plot);

    public OpStatus Check(ulong connectionId, int tileX, int tileY, out PlayerState state)
    {
        if (!_living.TryGet(connectionId, out state!, out Vector2 position) || _bags.IsBagLocked(connectionId))
        {
            return OpStatus.Forbidden;
        }

        if (!this.Plot.Covers(position, _tileSize, tileX, tileY))
        {
            return OpStatus.OutOfRange;
        }

        return _vehicles.IsRiding(state) ? OpStatus.Invalid : OpStatus.Ok; // ADR-105 D3: no work from the saddle.
    }
}
