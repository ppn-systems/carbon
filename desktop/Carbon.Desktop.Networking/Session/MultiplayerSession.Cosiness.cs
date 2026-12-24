// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.Session;

/// <summary>Room indicator of ADR-092: the client scores its own copy of the room with the server's rules.</summary>
public sealed partial class MultiplayerSession
{
    private RoomCosinessIndex? _cosiness;
    private ChunkWorld2D? _cosinessWorld;

    /// <inheritdoc/>
    public byte LocalPlayerCosinessLevel
    {
        get
        {
            lock (_world.Gate)
            {
                ChunkWorld2D? world = _world.ChunkWorld;
                if (world is null || _gameData.Structures.Current is not { } catalog || _world.Simulation is null || !_world.Simulation.Entities.IsAlive(_avatar.Entity))
                {
                    return 0;
                }

                if (!ReferenceEquals(world, _cosinessWorld))
                {
                    _cosiness = new RoomCosinessIndex(world.Buildings, world.Construction);
                    _cosinessWorld = world;
                }

                Vector2 pos = _world.Simulation.GetInterpolatedPosition(_avatar.Entity);
                RoomCosiness room = _cosiness!.Get(
                    (int)MathF.Floor(pos.X / _avatar.TileSize), (int)MathF.Floor(pos.Y / _avatar.TileSize), catalog);
                return room.OwnerId == 0 || room.OwnerId == StructureOwners.OwnerIdOf(_avatar.CharacterId) ? room.Level : (byte)0;
            }
        }
    }
}
