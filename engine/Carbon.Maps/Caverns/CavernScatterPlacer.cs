// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Caverns.Kinds;

namespace Carbon.Maps.Caverns;

/// <summary>Lays what a kind of mine has lying about its floor (ADR-194 D4).</summary>
internal sealed class CavernScatterPlacer(MineRow row)
{
    /// <summary>Places the prop of a roll on a tile, when the roll names one.</summary>
    public bool TryPlace(in CavernSpot spot, float roll, in CavernStance stance, List<CavernPropEntry> props)
    {
        float upTo = 0f;
        foreach (MineScatter item in row.Scatter)
        {
            if (item.NearWall && !spot.NearWall)
            {
                continue;
            }

            upTo += item.Chance;
            if (roll < upTo)
            {
                props.Add(stance.Put(in spot, item.Prop, isSolid: false));
                return true;
            }
        }

        return false;
    }
}
