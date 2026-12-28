// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// Debug screenshots (CARBON_DEBUG_BEDS, ADR-206): beds within reach of the spawn, the first east of it or north of it, the
/// second west or south.
/// </summary>
internal static class DebugBeds
{
    /// <summary>Places a bed for each letter of <paramref name="facings"/>, its head to that side.</summary>
    public static void Place(ChunkWorld2D world, int spawnX, int spawnY, string facings)
    {
        for (int i = 0; i < facings.Length; i++)
        {
            StructureRotation rotation = (StructureRotation)"nesw".IndexOf(facings[i], System.StringComparison.Ordinal);
            bool sideways = rotation is StructureRotation.East or StructureRotation.West;
            int side = i == 0 ? 1 : -1;
            int anchorX = sideways ? spawnX - 1 : spawnX + side;
            int anchorY = sideways ? spawnY - side : spawnY - 1;
            Put(world, anchorX, anchorY, sideways, rotation);
        }
    }

    private static void Put(ChunkWorld2D world, int anchorX, int anchorY, bool sideways, StructureRotation rotation)
    {
        HashSet<ChunkDelta> changed = [];
        for (int part = 0; part < 2; part++)
        {
            int offsetX = sideways ? part : 0;
            int offsetY = sideways ? 0 : part;
            int x = anchorX + offsetX;
            int y = anchorY + offsetY;
            // As a bed put up by a builder does (ADR-192 D2): the floor it stands on stays beneath it.
            StructureKind floor = world.Buildings.TryGetStructure(x, y, out StructureTile stands) && stands.Category == StructureCategory.Floor
                ? stands.Type
                : StructureKind.None;
            world.Buildings.ForcePlaceStructure(x, y, StructureKind.WoodBed);
            if (world.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta) && delta is not null)
            {
                StructureRecord record = new(StructureOwners.Village, (byte)offsetX, (byte)offsetY, rotation, floor);
                delta.Buildings.SetStructureRecord(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), record);
                _ = changed.Add(delta);
            }
        }

        // The records reach the world's own book by way of the deltas that hold them.
        foreach (ChunkDelta delta in changed)
        {
            _ = world.ImportDelta(delta);
        }
    }
}
