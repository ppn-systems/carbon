// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Needs;

/// <summary>
/// Rooms (ADR-092, ADR-125): the player's current room sets a rest and mood bonus, and a bedroom adds to the rest bonus of
/// whoever sleeps in its bed. Nothing else.
/// </summary>
internal sealed class RoomComfort : IRoomComfort
{
    private RoomCosinessIndex? _cosiness;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly StructureCatalog _catalog;
    private readonly NeedsService _needs;
    private readonly float _tileSize;

    public RoomComfort(
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        StructureCatalog catalog,
        NeedsService needs,
        float tileSize)
    {
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _catalog = catalog;
        _needs = needs;
        _tileSize = tileSize;
    }

    public void ApplyRoomComfortLocked(PlayerState state)
    {
        if (!_simulation.Entities.HasTransform(state.Entity))
        {
            return;
        }

        _cosiness ??= new RoomCosinessIndex(_chunkWorld.Buildings, _chunkWorld.Records);
        Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
        StructureCatalog catalog = _catalog;
        byte level = _cosiness.Get(TileSpace.TileOf(pos.X, _tileSize), TileSpace.TileOf(pos.Y, _tileSize), catalog).Level;
        float restBonus = catalog.Rules.Cosiness.RestBonusOf(level);
        if (state.RestMode == RestMode.SleepingComfortable && this.IsBedroomLocked(state))
        {
            restBonus += _needs.Config.BedroomRestBonus;
        }

        _needs.SetRoomComfort(state.Entity, restBonus, catalog.Rules.Cosiness.MoodBonusOf(level));
    }

    private bool IsBedroomLocked(PlayerState state)
    {
        int revision = _chunkWorld.Buildings.Revision;
        if (state.RestRoomRevision != revision || state.RestRoomBedX != state.RestBedTileX || state.RestRoomBedY != state.RestBedTileY)
        {
            state.RestIsBedroom = RoomRoleClassifier.Classify(_chunkWorld.Buildings, state.RestBedTileX, state.RestBedTileY).Role == RoomRole.Bedroom;
            state.RestRoomRevision = revision;
            state.RestRoomBedX = state.RestBedTileX;
            state.RestRoomBedY = state.RestBedTileY;
        }

        return state.RestIsBedroom;
    }
}
