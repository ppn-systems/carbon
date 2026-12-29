// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building.Beds;

/// <summary>
/// The one rule of which bed a player would lie in (ADR-206 D1): the server asks it on the tick and the client for the
/// key hint. A bed is in reach when the centre of either of its tiles is. Allocates nothing.
/// </summary>
public static class BedSearch
{
    /// <summary>
    /// Finds the closest free bed within <paramref name="reachTiles"/> of <paramref name="position"/>; a taken one is
    /// passed over and named only when no free one is in reach.
    /// </summary>
    public static BedChoice Find<TOccupancy>(
        BuildingGrid grid, RecordBook records, Vector2 position, float tileSize, float reachTiles, TOccupancy occupancy)
        where TOccupancy : IBedOccupancy
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(records);
        float reach = reachTiles * tileSize;
        int radius = (int)MathF.Ceiling(reachTiles);
        int centreX = (int)MathF.Floor(position.X / tileSize);
        int centreY = (int)MathF.Floor(position.Y / tileSize);
        float freeBest = float.MaxValue;
        float takenBest = float.MaxValue;
        BedPlace free = default;
        BedPlace taken = default;
        for (int y = centreY - radius; y <= centreY + radius; y++)
        {
            for (int x = centreX - radius; x <= centreX + radius; x++)
            {
                if (!TryGet(grid, records, x, y, out BedPlace bed))
                {
                    continue;
                }

                float distance = Vector2.Distance(new Vector2((x + 0.5f) * tileSize, (y + 0.5f) * tileSize), position);
                if (distance > reach)
                {
                    continue;
                }

                if (occupancy.IsTaken(in bed))
                {
                    if (distance < takenBest)
                    {
                        (takenBest, taken) = (distance, bed);
                    }
                }
                else if (distance < freeBest)
                {
                    (freeBest, free) = (distance, bed);
                }
            }
        }

        if (freeBest < float.MaxValue)
        {
            return new BedChoice(BedChoiceKind.Free, free);
        }

        return takenBest < float.MaxValue ? new BedChoice(BedChoiceKind.Taken, taken) : default;
    }

    /// <summary>Gets the bed that covers a tile and still stands.</summary>
    public static bool TryGet(BuildingGrid grid, RecordBook records, int tileX, int tileY, out BedPlace bed)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(records);
        bed = default;
        if (!grid.TryGetStructure(tileX, tileY, out StructureTile tile) || tile.Type != StructureKind.WoodBed || tile.IsDestroyed)
        {
            return false;
        }

        // A piece without a record is a single tile that faces north.
        _ = records.TryGetRecord(tileX, tileY, out StructureRecord record);
        bed = new BedPlace(tileX - record.AnchorOffsetX, tileY - record.AnchorOffsetY, record.Rotation);
        return true;
    }
}
