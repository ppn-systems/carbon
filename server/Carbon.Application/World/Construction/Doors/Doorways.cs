// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Construction.Doors;

/// <summary>
/// A player's hold-open and close toggle of a door, and what the doors are after a start (ADR-046). Never takes a lock; call
/// the members under the world lock.
/// </summary>
internal sealed class Doorways(ChunkWorld2D chunkWorld, AutoDoors automatic, PieceChanges changes)
{
    /// <summary>
    /// Closes an open door, however it was opened, and holds a closed one open; closing suppresses its auto-open for a while.
    /// Tells the world.
    /// </summary>
    /// <returns><see langword="false"/> when there is no door on the tile.</returns>
    public bool TryToggleLocked(int tileX, int tileY, out StructureTile updated, out uint revision)
    {
        revision = 0;
        if (!chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile existing) ||
            existing.Category != StructureCategory.Door)
        {
            updated = default;
            return false;
        }

        DoorState target = existing.DoorState == DoorState.Closed ? DoorState.HoldOpen : DoorState.Closed;
        if (!chunkWorld.Buildings.SetDoorState(tileX, tileY, target, out updated))
        {
            return false;
        }

        if (target == DoorState.Closed)
        {
            automatic.SuppressAutoOpen(tileX, tileY);
        }

        changes.DoorMoved(tileX, tileY);
        revision = BuildReplies.RevisionAt(chunkWorld, tileX, tileY);
        return true;
    }

    /// <summary>
    /// Closes the doors that opened by themselves before the world was saved: their closing timers lived in memory. Held
    /// doors stay open, and a furnace is not a door. Call once the saved chunks are loaded.
    /// </summary>
    public void CloseAutoOpenedLocked()
    {
        List<(int X, int Y)> open = [];
        ReadOnlySpan<ChunkDelta> deltas = chunkWorld.Deltas;
        for (int d = 0; d < deltas.Length; d++)
        {
            ChunkDelta delta = deltas[d];
            foreach (KeyValuePair<int, StructureTile> kvp in delta.Buildings.Structures)
            {
                if (kvp.Value.Category == StructureCategory.Door && kvp.Value.DoorState == DoorState.Open)
                {
                    open.Add(((delta.ChunkX * Chunk2D.Size) + (kvp.Key % Chunk2D.Size), (delta.ChunkY * Chunk2D.Size) + (kvp.Key / Chunk2D.Size)));
                }
            }
        }

        foreach ((int x, int y) in open)
        {
            if (chunkWorld.Buildings.SetDoorState(x, y, DoorState.Closed, out _))
            {
                changes.DoorClosedAtStart(x, y);
            }
        }
    }
}
