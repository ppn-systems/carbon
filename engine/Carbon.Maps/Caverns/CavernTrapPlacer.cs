// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Caverns.Kinds;

namespace Carbon.Maps.Caverns;

/// <summary>Lays the floor traps of a kind, thicker with the tier and never near the ladder (ADR-194 D6).</summary>
internal sealed class CavernTrapPlacer(MineRow row, float density)
{
    /// <summary>No trap lies this near the ladder, in tiles.</summary>
    public const int LadderClearTiles = 8;

    /// <summary>Places the trap of a roll on a tile, when the roll names one.</summary>
    public void Place(in CavernSpot spot, float roll, in CavernStance stance, List<CavernPropEntry> props)
    {
        if (spot.DistanceSqFromLadder <= LadderClearTiles * LadderClearTiles)
        {
            return;
        }

        float upTo = 0f;
        foreach (MineScatter trap in row.Traps)
        {
            upTo += trap.Chance * density;
            if (roll < upTo)
            {
                props.Add((stance with { Scale = 1f }).Put(in spot, trap.Prop, isSolid: false));
                return;
            }
        }
    }
}
