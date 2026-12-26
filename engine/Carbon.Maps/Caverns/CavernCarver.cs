// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Noise;

namespace Carbon.Maps.Caverns;

/// <summary>Opens the tiles of a pocket's floor that a chamber or a tunnel of its layout covers.</summary>
internal static class CavernCarver
{
    public static void Carve(CavernFloor floor, CavernLayout layout, FractalNoise2D wallNoise)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        const int GridSize = CavernPocketPlan.GridSize;
        IReadOnlyList<CavernChamber> chambers = layout.Chambers;
        IReadOnlyList<CavernTunnel> tunnels = layout.Tunnels;

        for (int ly = 2; ly < GridSize - 2; ly++)
        {
            float py = ly - HalfExtent;
            for (int lx = 2; lx < GridSize - 2; lx++)
            {
                float px = lx - HalfExtent;
                if (!InAnyBounds(chambers, tunnels, px, py))
                {
                    continue;
                }

                float n = (wallNoise.Evaluate(px * 0.08f, py * 0.08f, octaves: 2) - 0.5f) * 2f;
                if (TryFindChamber(chambers, px, py, n, out CavernChamberKind kind))
                {
                    floor.Open(lx, ly, kind);
                }
                else if (InAnyTunnel(tunnels, px, py, n))
                {
                    floor.Open(lx, ly, CavernChamberKind.MidGrotto);
                }
            }
        }
    }

    // The cheap test first: most tiles lie outside every box and need no noise.
    private static bool InAnyBounds(IReadOnlyList<CavernChamber> chambers, IReadOnlyList<CavernTunnel> tunnels, float x, float y)
    {
        for (int c = 0; c < chambers.Count; c++)
        {
            if (chambers[c].Bounds.Contains(x, y))
            {
                return true;
            }
        }

        for (int t = 0; t < tunnels.Count; t++)
        {
            if (tunnels[t].Bounds.Contains(x, y))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryFindChamber(IReadOnlyList<CavernChamber> chambers, float x, float y, float noise, out CavernChamberKind kind)
    {
        for (int c = 0; c < chambers.Count; c++)
        {
            CavernChamber chamber = chambers[c];
            if (chamber.Bounds.Contains(x, y) && chamber.Opens(x, y, noise))
            {
                kind = chamber.Kind;
                return true;
            }
        }

        kind = default;
        return false;
    }

    private static bool InAnyTunnel(IReadOnlyList<CavernTunnel> tunnels, float x, float y, float noise)
    {
        for (int t = 0; t < tunnels.Count; t++)
        {
            CavernTunnel tunnel = tunnels[t];
            if (tunnel.Bounds.Contains(x, y) && tunnel.Opens(x, y, noise))
            {
                return true;
            }
        }

        return false;
    }
}
