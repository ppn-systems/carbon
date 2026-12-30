// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// The server's news of a tile's structure: placed, damaged, demolished, a door's state or the open-to-sky mark. Changes
/// the client's map, queues what has to be drawn again and says what a blow did. Runs under the world lock.
/// </summary>
/// <param name="world">The replicated world.</param>
/// <param name="feedback">Where impacts go.</param>
internal sealed class PieceNews(ReplicatedWorld world, SessionFeedback feedback)
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
    private readonly List<(int X, int Y)> _roomTiles = new(64);

    /// <summary>Takes the news.</summary>
    /// <returns>Whether the tile is as it was and unharmed: a structure that stood there resisted whatever was done.</returns>
    public bool ApplyLocked(in WorldInboxEvent news)
    {
        ChunkWorld2D world = _world.ChunkWorld!;
        (int tileX, int tileY, byte type, byte door) = (news.TileX, news.TileY, news.StructureType, news.DoorState);

        // The mark is part of the tile's state and stands on bare ground too.
        bool marked = world.Buildings.SetNoRoof(tileX, tileY, news.NoRoof);
        if (marked)
        {
            _world.Changed.QueueMapAround(tileX, tileY);
            _world.Changed.QueueTile(tileX, tileY);
            _world.Changed.QueueMeshesAround(tileX, tileY, 1);
        }

        bool stood = world.Buildings.TryGetStructure(tileX, tileY, out StructureTile before);
        bool unchanged = !marked && stood && type != 0 && before.IsOccupied && !before.IsDestroyed &&
            before.Type == (StructureKind)type && (byte)before.DoorState == door;
        if (unchanged && news.IsDamaged)
        {
            this.Struck(tileX, tileY, before.Type, destroyed: false);
            return false;
        }

        _world.Changed.QueueMapAround(tileX, tileY);
        this.Change(world, tileX, tileY, type, door);
        if (news.IsDamaged)
        {
            this.Struck(tileX, tileY, stood ? before.Type : (StructureKind)type, destroyed: type == 0);
        }

        return unchanged;
    }

    private void Change(ChunkWorld2D world, int tileX, int tileY, byte type, byte door)
    {
        TileDrawing before = TileDrawing.Read(world, tileX, tileY);

        // The rooms around are only known before the change that opens them, so they are read first.
        _roomTiles.Clear();
        if (!world.Buildings.TryGetStructure(tileX, tileY, out StructureTile standing) || standing.Type != (StructureKind)type)
        {
            world.Buildings.Roofs.CollectRoomsBeside(tileX, tileY, _roomTiles);
        }

        if (type == 0)
        {
            _ = world.Buildings.TryDemolishStructure(tileX, tileY);
        }
        else
        {
            world.Buildings.ForcePlaceStructure(tileX, tileY, (StructureKind)type);

            // The fresh tile is closed and unlit; each setter acts only on its own kind of structure.
            _ = world.Buildings.SetDoorState(tileX, tileY, (DoorState)door, out _);
            _ = world.Buildings.SetFurnaceLit(tileX, tileY, door == (byte)DoorState.Open, out _);
        }

        // A repair sends the structure again for every step of its health: a picture that stays needs no new mesh.
        TileDrawing after = TileDrawing.Read(world, tileX, tileY);
        if (after.LooksAs(in before))
        {
            return;
        }

        _world.Changed.QueueTile(tileX, tileY);
        _world.Changed.QueueMeshesAround(tileX, tileY, before.ReachTo(in after));
        if (before.ClosesRoom == after.ClosesRoom)
        {
            return;
        }

        world.Buildings.Roofs.CollectRoomsBeside(tileX, tileY, _roomTiles);
        foreach ((int x, int y) in _roomTiles)
        {
            _world.Changed.QueueMeshesAround(x, y, 1);
        }
    }

    private void Struck(int tileX, int tileY, StructureKind structure, bool destroyed)
    {
        float tileSize = _world.ChunkWorld!.TileSize;
        _feedback.PropImpacts.Add(new PropImpactEvent(
            tileX,
            tileY,
            new Vector2((tileX + 0.5f) * tileSize, (tileY + 0.5f) * tileSize),
            MapPropKind.None,
            PropCategory.Structure,
            DamageDealt: 10f,
            CurrentDurability: destroyed ? 0f : 1f,
            MaxDurability: 100f,
            HarvestTier: 0,
            IsDestroyed: destroyed,
            WasTierBlocked: false,
            Structure: structure));
    }
}
