// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World;

/// <summary>Decorated rooms (ADR-092): the player's current room sets a rest and mood bonus, nothing else.</summary>
public sealed partial class AuthoritativeWorld
{
    private RoomCosinessIndex? _cosiness;

    private void ApplyRoomComfortLocked(PlayerState state)
    {
        if (!_simulation.Entities.HasTransform(state.Entity))
        {
            return;
        }

        _cosiness ??= new RoomCosinessIndex(_chunkWorld.Buildings, _chunkWorld.Construction);
        Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
        StructureCatalog catalog = _construction.Catalog;
        byte level = _cosiness.Get((int)MathF.Floor(pos.X / this.TileSize), (int)MathF.Floor(pos.Y / this.TileSize), catalog).Level;
        _needs.SetRoomComfort(state.Entity, catalog.Rules.Cosiness.RestBonusOf(level), catalog.Rules.Cosiness.MoodBonusOf(level));
    }
}
