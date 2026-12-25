// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Hydrology.Rivers;

/// <summary>Finds the springs whose rivers can reach a region, highest first.</summary>
internal sealed class SpringFinder
{
    private readonly ulong _seed;

    public SpringFinder(ulong seed) => _seed = seed;

    /// <summary>Gets the springs round the region whose first tile is (<paramref name="x0"/>, <paramref name="y0"/>).</summary>
    public List<Spring> Find(in RoutingGrid grid, float[] relief, int x0, int y0)
    {
        List<Spring> springs = new(128);
        int g = grid.Side;
        int s0x = DeterministicMath.FloorDiv(x0 - RiverNetwork.MaxRiverLength, RiverNetwork.SourceSpacing);
        int s0y = DeterministicMath.FloorDiv(y0 - RiverNetwork.MaxRiverLength, RiverNetwork.SourceSpacing);
        int s1x = DeterministicMath.FloorDiv(x0 + RiverNetwork.RegionSize + RiverNetwork.MaxRiverLength, RiverNetwork.SourceSpacing);
        int s1y = DeterministicMath.FloorDiv(y0 + RiverNetwork.RegionSize + RiverNetwork.MaxRiverLength, RiverNetwork.SourceSpacing);

        for (int sy = s0y; sy <= s1y; sy++)
        {
            for (int sx = s0x; sx <= s1x; sx++)
            {
                ulong h = SpatialHash.Hash(_seed ^ 0x5D1C3A7B9E2F4061UL, sx, sy);
                if ((h & 0xFF) >= 136)
                {
                    continue; // ~53% of candidates yield springs
                }

                int px = (sx * RiverNetwork.SourceSpacing) + (int)((h >> 8) % RiverNetwork.SourceSpacing);
                int py = (sy * RiverNetwork.SourceSpacing) + (int)((h >> 24) % RiverNetwork.SourceSpacing);
                int cx = DeterministicMath.FloorDiv(px, RiverNetwork.Cell) - grid.OriginX;
                int cy = DeterministicMath.FloorDiv(py, RiverNetwork.Cell) - grid.OriginY;
                if (cx < 1 || cy < 1 || cx >= g - 1 || cy >= g - 1)
                {
                    continue;
                }

                float r = relief[(cy * g) + cx];
                if (r is >= RiverNetwork.MinSourceRelief and <= RiverNetwork.MaxSourceRelief)
                {
                    springs.Add(new Spring(r, cx, cy));
                }
            }
        }

        springs.Sort(static (a, b) => b.Relief != a.Relief ? b.Relief.CompareTo(a.Relief) : (a.Cy != b.Cy ? a.Cy.CompareTo(b.Cy) : a.Cx.CompareTo(b.Cx)));
        return springs;
    }
}
