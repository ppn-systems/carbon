// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Primitives.Math;
using Carbon.Primitives.Random;

namespace Carbon.Maps.Caverns;

/// <summary>
/// The chambers and tunnels of one cavern pocket as the seed draws them, in tiles from the entrance (ADR-076). Every chamber
/// is joined to the entrance vestibule by tunnels.
/// </summary>
internal sealed class CavernLayout
{
    private CavernLayout(IReadOnlyList<CavernChamber> chambers, IReadOnlyList<CavernTunnel> tunnels)
    {
        this.Chambers = chambers;
        this.Tunnels = tunnels;
    }

    public IReadOnlyList<CavernChamber> Chambers { get; }

    public IReadOnlyList<CavernTunnel> Tunnels { get; }

    public static CavernLayout Draw(ulong pocketSeed)
    {
        DeterministicRandom rng = new(pocketSeed);
        List<CavernChamber> chambers = BuildChambers(ref rng);
        List<CavernTunnel> tunnels = BuildTunnels(chambers, ref rng);
        return new CavernLayout(chambers, tunnels);
    }

    private static List<CavernChamber> BuildChambers(ref DeterministicRandom rng)
    {
        const int HalfExtent = CavernPocketPlan.HalfExtent;
        List<CavernChamber> chambers = new(10)
        {
            new(0f, 0f, 8.5f, 8.5f, 1f, 0f, CavernChamberKind.EntranceVestibule),
        };

        int ring1Count = rng.NextInt(3, 5);
        float ring1Offset = rng.NextFloat(0f, MathF.Tau);
        for (int i = 0; i < ring1Count; i++)
        {
            float angle = ring1Offset + (i * (MathF.Tau / ring1Count)) + rng.NextFloat(-0.32f, 0.32f);
            float dist = rng.NextFloat(22f, 34f);
            float rx = rng.NextFloat(8.0f, 12.0f);
            float ry = rng.NextFloat(7.5f, 11.5f);
            float rot = rng.NextFloat(0f, MathF.PI);
            chambers.Add(new CavernChamber(
                DeterministicMath.Cos(angle) * dist,
                DeterministicMath.Sin(angle) * dist,
                rx,
                ry,
                DeterministicMath.Cos(rot),
                DeterministicMath.Sin(rot),
                CavernChamberKind.MidGrotto));
        }

        int ring2Count = rng.NextInt(4, 6);
        float ring2Offset = ring1Offset + (MathF.PI / Math.Max(1, ring2Count));
        for (int i = 0; i < ring2Count; i++)
        {
            float angle = ring2Offset + (i * (MathF.Tau / ring2Count)) + rng.NextFloat(-0.26f, 0.26f);
            float dist = rng.NextFloat(43f, 57f);
            bool isGrand = i == 0 || (ring2Count >= 5 && i == 2);
            float rx = isGrand ? rng.NextFloat(11.5f, 14.5f) : rng.NextFloat(7.5f, 10.5f);
            float ry = isGrand ? rng.NextFloat(10.5f, 13.5f) : rng.NextFloat(7.0f, 10.0f);
            float rot = rng.NextFloat(0f, MathF.PI);
            float cx = Math.Clamp(DeterministicMath.Cos(angle) * dist, -HalfExtent + rx + 6f, HalfExtent - rx - 6f);
            float cy = Math.Clamp(DeterministicMath.Sin(angle) * dist, -HalfExtent + ry + 6f, HalfExtent - ry - 6f);
            CavernChamberKind kind = isGrand ? CavernChamberKind.GrandHall : CavernChamberKind.OreAlcove;
            chambers.Add(new CavernChamber(cx, cy, rx, ry, DeterministicMath.Cos(rot), DeterministicMath.Sin(rot), kind));
        }

        return chambers;
    }

    private static List<CavernTunnel> BuildTunnels(List<CavernChamber> chambers, ref DeterministicRandom rng)
    {
        int n = chambers.Count;
        bool[] connected = new bool[n];
        connected[0] = true;

        List<CavernTunnel> tunnels = new(n + 2);
        HashSet<int> edgeSet = new(n + 2);

        for (int step = 1; step < n; step++)
        {
            int bestFrom = 0;
            int bestTo = 1;
            float bestDistSq = float.MaxValue;
            for (int u = 0; u < n; u++)
            {
                if (!connected[u])
                {
                    continue;
                }

                for (int v = 0; v < n; v++)
                {
                    if (connected[v])
                    {
                        continue;
                    }

                    float dx = chambers[v].LocalX - chambers[u].LocalX;
                    float dy = chambers[v].LocalY - chambers[u].LocalY;
                    float dSq = (dx * dx) + (dy * dy);
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestFrom = u;
                        bestTo = v;
                    }
                }
            }

            connected[bestTo] = true;
            _ = edgeSet.Add(PackEdge(bestFrom, bestTo));
            tunnels.Add(CreateCurvedTunnel(chambers[bestFrom], chambers[bestTo], ref rng));
        }

        // Add up to 2 loop tunnels between nearby chambers so players can loop rather than backtrack.
        int extraLoops = 0;
        for (int u = 1; u < n && extraLoops < 2; u++)
        {
            for (int v = u + 1; v < n && extraLoops < 2; v++)
            {
                int key = PackEdge(u, v);
                if (edgeSet.Contains(key))
                {
                    continue;
                }

                float dx = chambers[v].LocalX - chambers[u].LocalX;
                float dy = chambers[v].LocalY - chambers[u].LocalY;
                if ((dx * dx) + (dy * dy) <= 40f * 40f && rng.NextFloat(0f, 1f) < 0.6f)
                {
                    _ = edgeSet.Add(key);
                    tunnels.Add(CreateCurvedTunnel(chambers[u], chambers[v], ref rng));
                    extraLoops++;
                }
            }
        }

        return tunnels;
    }

    private static CavernTunnel CreateCurvedTunnel(in CavernChamber a, in CavernChamber b, ref DeterministicRandom rng)
    {
        Vector2 start = new(a.LocalX, a.LocalY);
        Vector2 end = new(b.LocalX, b.LocalY);
        Vector2 delta = end - start;
        float len = MathF.Max(1f, delta.Length());
        Vector2 normal = new(-delta.Y / len, delta.X / len);
        float bend = rng.NextFloat(4.5f, 10.5f) * (rng.NextFloat(0f, 1f) < 0.5f ? -1f : 1f);
        Vector2 control = ((start + end) * 0.5f) + (normal * bend);
        float halfWidth = rng.NextFloat(2.9f, 3.8f);
        return new CavernTunnel(start, control, end, halfWidth);
    }

    private static int PackEdge(int u, int v) => u < v ? (u << 8) | v : (v << 8) | u;
}
