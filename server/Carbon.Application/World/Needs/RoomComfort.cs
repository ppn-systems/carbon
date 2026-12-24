// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Construction;
using Carbon.Application.World.Players;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using System;
using System.Numerics;

namespace Carbon.Application.World.Needs;

/// <summary>Decorated rooms (ADR-092): the player's current room sets a rest and mood bonus, nothing else.</summary>
internal sealed class RoomComfort
{
    private RoomCosinessIndex? _cosiness;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly ConstructionService _construction;
    private readonly NeedsService _needs;
    private readonly float _tileSize;

    public RoomComfort(
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        ConstructionService construction,
        NeedsService needs,
        float tileSize)
    {
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _construction = construction;
        _needs = needs;
        _tileSize = tileSize;
    }

    public void ApplyRoomComfortLocked(PlayerState state)
    {
        if (!_simulation.Entities.HasTransform(state.Entity))
        {
            return;
        }

        _cosiness ??= new RoomCosinessIndex(_chunkWorld.Buildings, _chunkWorld.Construction);
        Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
        StructureCatalog catalog = _construction.Catalog;
        byte level = _cosiness.Get((int)MathF.Floor(pos.X / _tileSize), (int)MathF.Floor(pos.Y / _tileSize), catalog).Level;
        _needs.SetRoomComfort(state.Entity, catalog.Rules.Cosiness.RestBonusOf(level), catalog.Rules.Cosiness.MoodBonusOf(level));
    }
}
