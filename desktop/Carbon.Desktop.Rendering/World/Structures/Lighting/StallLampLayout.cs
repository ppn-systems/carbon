// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>
/// Where the lanterns of a town hang: every pillar of the town hub and every one a village built carries one. A plain
/// picture gives the two front pillars of one stall one light that falls on the trader behind the counter. A pillar a player
/// built stays dark, because light costs a torch there.
/// </summary>
internal sealed class StallLampLayout
{
    // A front pillar has no other pillar this many tiles to the south, and two share a light at most this far apart.
    private const int FrontClearance = 4;
    private const int PairSpan = 4;

    /// <summary>How far below the top of its tile the glass of a lantern hangs, in tiles: under the cap of the post.</summary>
    internal const float GlassDepth = 1f / 16f;

    /// <summary>Where the glass of the lantern on the pillar of <paramref name="tx"/>, <paramref name="ty"/> hangs.</summary>
    public static Vector2 GlassOf(int tx, int ty, float tileSize) => new((tx + 0.5f) * tileSize, (ty + GlassDepth) * tileSize);

    private readonly List<(int Tx, int Ty)> _lanterns = [];
    private readonly List<(int Tx, int Ty)> _fronts = [];
    private readonly List<Vector2> _lamps = [];

    /// <summary>Gets the pillars with a lantern.</summary>
    public IReadOnlyList<(int Tx, int Ty)> Lanterns => _lanterns;

    /// <summary>Gets where the lights of a plain picture are, one for each pair.</summary>
    public IReadOnlyList<Vector2> Lamps => _lamps;

    /// <summary>Hangs the lanterns on the pillars that are loaded.</summary>
    /// <param name="chunkWorld">The world, for who built each pillar.</param>
    /// <param name="world">Which kind of world it is.</param>
    /// <param name="pillars">Every roof pillar loaded.</param>
    public void Hang(ChunkWorld2D chunkWorld, WorldKind world, ReadOnlySpan<(int Tx, int Ty)> pillars)
    {
        ArgumentNullException.ThrowIfNull(chunkWorld);
        _lanterns.Clear();
        _fronts.Clear();
        _lamps.Clear();
        float tileSize = chunkWorld.TileSize;
        foreach ((int tx, int ty) in pillars)
        {
            // The record says who built it: a player's pillar stays dark, also inside a village.
            bool town = world == WorldKind.TownHub ||
                (chunkWorld.Records.TryGetRecord(tx, ty, out StructureRecord record) && record.OwnerId == StructureOwners.Village);
            if (town)
            {
                _lanterns.Add((tx, ty));
                if (IsFront(chunkWorld.Buildings, tx, ty))
                {
                    _fronts.Add((tx, ty));
                }
            }
        }

        // West to east, row by row, so that two pillars of one stall meet as a pair.
        _fronts.Sort(static (a, b) => a.Ty != b.Ty ? a.Ty.CompareTo(b.Ty) : a.Tx.CompareTo(b.Tx));
        for (int i = 0; i < _fronts.Count; i++)
        {
            (int tx, int ty) = _fronts[i];
            bool paired = i + 1 < _fronts.Count && _fronts[i + 1].Ty == ty && _fronts[i + 1].Tx - tx <= PairSpan;
            if (paired)
            {
                float middle = (tx + _fronts[i + 1].Tx + 1) * 0.5f * tileSize;
                _lamps.Add(new Vector2(middle, (ty + 0.5f - 1.5f) * tileSize));
                i++;
            }
            else
            {
                _lamps.Add(GlassOf(tx, ty, tileSize));
            }
        }
    }

    private static bool IsFront(BuildingGrid buildings, int tx, int ty)
    {
        for (int south = 1; south <= FrontClearance; south++)
        {
            if (buildings.TryGetStructure(tx, ty + south, out StructureTile tile) && tile.Type == StructureKind.RoofPillar && !tile.IsDestroyed)
            {
                return false;
            }
        }

        return true;
    }
}
