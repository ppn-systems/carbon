// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.App.Abstractions.World.Construction;
using Carbon.App.Networking.Core;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.App.Networking.World.Chunks;

/// <summary>
/// A chunk the server sends again in answer to a structure push. The push already applied what it named, so only the
/// tiles that differ from the client's world queue their chunks: the picture equals a full rebuild without baking the
/// rest. Runs under the world lock.
/// </summary>
/// <param name="world">The replicated world.</param>
internal sealed class ChunkRefresh(ReplicatedWorld world)
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly List<(int X, int Y)> _roomTiles = new(64);
    private readonly List<(int X, int Y)> _roomTilesAfter = new(64);
    private readonly List<TileChange> _changes = new(32);

    public void ApplyLocked(ChunkDelta delta)
    {
        ChunkWorld2D world = _world.ChunkWorld!;
        this.FindChanges(world, delta);

        // A wall brought down while the client was not looking comes with the chunk, not with a blow.
        HiddenChamberSite? chamber = ChamberReveal.Near(world, delta.ChunkX * Chunk2D.Size, delta.ChunkY * Chunk2D.Size);
        bool closed = chamber is not null && HiddenChambers.IsClosed(world, chamber);
        if (!world.ImportDelta(delta))
        {
            return;
        }

        if (closed && !HiddenChambers.IsClosed(world, chamber!))
        {
            ChamberReveal.Queue(_world.Changed, chamber!);
        }

        // The map also draws the trees a delta carries.
        _world.Changed.AddMap(delta.ChunkX, delta.ChunkY);
        foreach (TileChange change in _changes)
        {
            _world.Changed.QueueMapAround(change.X, change.Y);
            _world.Changed.QueueTile(change.X, change.Y);
            _world.Changed.QueueMeshesAround(change.X, change.Y, change.Reach);
            if (change.RoomsChange)
            {
                world.Buildings.Roofs.CollectRoomsBeside(change.X, change.Y, _roomTilesAfter);
            }
        }

        this.QueueRooms(_roomTiles);
        this.QueueRooms(_roomTilesAfter);
    }

    // Read before the import: what differs, and the rooms that a change is about to open.
    private void FindChanges(ChunkWorld2D world, ChunkDelta delta)
    {
        int baseX = delta.ChunkX * Chunk2D.Size;
        int baseY = delta.ChunkY * Chunk2D.Size;
        _changes.Clear();
        _roomTiles.Clear();
        _roomTilesAfter.Clear();
        for (int index = 0; index < Chunk2D.Size * Chunk2D.Size; index++)
        {
            int x = baseX + (index % Chunk2D.Size);
            int y = baseY + (index / Chunk2D.Size);

            bool has = delta.Buildings.Structures.TryGetValue(index, out StructureTile sent) && sent.IsOccupied;
            _ = delta.Buildings.StructureRecords.TryGetValue(index, out StructureRecord record);

            // A site the client only learns of here: the doors and walls beside it turn towards it.
            bool siteAfter = delta.Buildings.Sites.TryGetValue(index, out ConstructionSite? site) && WallLikeSites.Includes(site.Type);
            if (WallLikeSites.IsAnchoredAt(world, x, y) != siteAfter)
            {
                _world.Changed.QueueMeshesAround(x, y, 1);
            }

            // A floor being laid under a piece is baked beneath it.
            if (FloorSitesUnderPieces.StageAt(world, x, y) != FloorSitesUnderPieces.StageOf(world, in sent, site))
            {
                _world.Changed.QueueMeshesAround(x, y, 1);
            }

            TileDrawing before = TileDrawing.Read(world, x, y);
            TileDrawing after = TileDrawing.Of(has, in sent, in record);
            if (before.LooksAs(in after) && world.Buildings.Roofs.IsNoRoofAt(x, y) == delta.Buildings.NoRoofTiles.Contains(index))
            {
                continue;
            }

            bool roomsChange = before.ClosesRoom != after.ClosesRoom;
            _changes.Add(new TileChange(x, y, before.ReachTo(in after), roomsChange));

            // The rooms around are only known before the change that opens them.
            if (roomsChange)
            {
                world.Buildings.Roofs.CollectRoomsBeside(x, y, _roomTiles);
            }
        }
    }

    private void QueueRooms(List<(int X, int Y)> tiles)
    {
        foreach ((int x, int y) in tiles)
        {
            _world.Changed.QueueMeshesAround(x, y, 1);
        }
    }

    private readonly record struct TileChange(int X, int Y, int Reach, bool RoomsChange);
}
