// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.World;

/// <summary>How cosy the room the hero stands in is (ADR-092).</summary>
/// <param name="world">The replicated world.</param>
/// <param name="avatar">Where the hero stands and who they are.</param>
/// <param name="structures">The structures' definitions in use.</param>
internal sealed class RoomComfort(ReplicatedWorld world, LocalAvatar avatar, SyncedStructureCatalog structures)
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly LocalAvatar _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
    private readonly SyncedStructureCatalog _structures = structures ?? throw new ArgumentNullException(nameof(structures));
    private RoomCosinessIndex? _rooms;
    private ChunkWorld2D? _roomsOf;

    /// <summary>Gets the cosiness level of the room, when it is the hero's or nobody's; otherwise zero.</summary>
    public byte Level
    {
        get
        {
            lock (_world.Gate)
            {
                ChunkWorld2D? world = _world.ChunkWorld;
                if (world is null || _structures.Current is not { } catalog || _world.Simulation is null || !_world.Simulation.Entities.IsAlive(_avatar.Entity))
                {
                    return 0;
                }

                if (!ReferenceEquals(world, _roomsOf))
                {
                    _rooms = new RoomCosinessIndex(world.Buildings, world.Construction);
                    _roomsOf = world;
                }

                Vector2 pos = _world.Simulation.History.GetInterpolatedPosition(_avatar.Entity);
                RoomCosiness room = _rooms!.Get(
                    (int)MathF.Floor(pos.X / _avatar.TileSize), (int)MathF.Floor(pos.Y / _avatar.TileSize), catalog);
                return room.OwnerId == 0 || room.OwnerId == StructureOwners.OwnerIdOf(_avatar.CharacterId) ? room.Level : (byte)0;
            }
        }
    }

    /// <summary>Forgets the rooms: the world they were read in is left.</summary>
    public void ForgetLocked()
    {
        _rooms = null;
        _roomsOf = null;
    }
}
