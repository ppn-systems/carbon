// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Navigation;
using Carbon.Maps.Streaming;
using Carbon.Physics.Obstacles;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// What the walkability grid says of real worlds, those of <see cref="WorldCollisionRecordedRunTests"/>: of every tile
/// around the places something stands, for four masks, and of 200 searches on each.
/// </summary>
public sealed class TileWalkabilityRecordedRunTests
{
    private const float TileSize = 32f;
    private const int Searches = 200;

    private static readonly uint[] s_masks =
    [
        uint.MaxValue,
        uint.MaxValue & ~TerrainMask.DeepWater,
        uint.MaxValue & ~TerrainMask.Grounded,
        TerrainMask.WaterBound(uint.MaxValue, 2, 5),
    ];

    [Theory]
    [InlineData("open-12345", "tiles=be4cf121c116c836", "paths=743749796036e52a")]
    [InlineData("open-777", "tiles=7d895cbdb1112606", "paths=c95531e1b29e6fef")]
    [InlineData("cavern", "tiles=e0b5840571ec3e29", "paths=7576eb9b39afe399")]
    [InlineData("skyhaven", "tiles=621ddb25bce40c73", "paths=a230662f2019ea0e")]
    [InlineData("village", "tiles=ffb290c518286cac", "paths=85fa59a663d4d4af")]
    public void Grid_OverRealWorlds_KeepsEveryAnswer(string name, string tiles, string paths)
    {
        (ChunkWorld2D world, List<Vector2> sites) = WorldCollisionRecordedRunTests.Build(name);
        TileWalkabilityGrid grid = world.NavGrid;
        ulong tileHash = Fnv1a64.OffsetBasis;

        for (int i = 0; i < sites.Count; i += 4)
        {
            (int sx, int sy) = TileOf(sites[i]);
            for (int y = sy - 2; y <= sy + 2; y++)
            {
                for (int x = sx - 2; x <= sx + 2; x++)
                {
                    tileHash = OfTile(tileHash, grid, x, y);
                }
            }
        }

        DeterministicRandom random = new(404UL);
        ulong pathHash = Fnv1a64.OffsetBasis;
        GridPathfinder pathfinder = new(2048);
        Span<(int X, int Y)> path = stackalloc (int X, int Y)[256];
        int found = 0;

        for (int i = 0; i < Searches; i++)
        {
            (int fx, int fy) = TileOf(sites[random.NextInt(0, sites.Count)]);
            (int tx, int ty) = (fx + random.NextInt(-16, 17), fy + random.NextInt(-16, 17));
            ITileWalkabilityGrid masked = grid.ForTerrainMask(s_masks[i % s_masks.Length]);
            PathSearchStatus status = pathfinder.FindPath(masked, (fx, fy), (tx, ty), path, out int length);

            found += status == PathSearchStatus.Found ? 1 : 0;
            pathHash = Add(Add(pathHash, (int)status), length);
            for (int step = 0; step < length; step++)
            {
                pathHash = Add(Add(pathHash, path[step].X), path[step].Y);
            }
        }

        found.Should().BeGreaterThan(10, "the searches find ways");
        new[] { $"tiles={tileHash:x16}", $"paths={pathHash:x16}" }.Should().Equal(tiles, paths);
    }

    private static ulong OfTile(ulong hash, TileWalkabilityGrid grid, int x, int y)
    {
        hash = Add(Add(hash, x), y);
        hash = Add(Add(hash, grid.GetHeightLevel(x, y)), grid.GetSurfaceHeightLevel((x + 0.3f) * TileSize, (y + 0.7f) * TileSize, TileSize));
        foreach (uint mask in s_masks)
        {
            ITileWalkabilityGrid masked = grid.ForTerrainMask(mask);
            hash = Add(Add(hash, (int)grid.GetWalkability(x, y)), BitConverter.SingleToInt32Bits(masked.GetMoveCost(x, y)));
            hash = Add(Add(hash, masked.IsWalkable(x, y) ? 1 : 0), masked.IsClearToStandOn(x, y) ? 1 : 0);
            hash = Add(hash, grid.IsOpen(x, y, mask) ? 1 : 0);
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx != 0 || dy != 0)
                    {
                        hash = Add(hash, grid.CanTraverse(x, y, x + dx, y + dy, mask) ? 1 : 0);
                    }
                }
            }
        }

        return hash;
    }

    private static (int X, int Y) TileOf(Vector2 at) => ((int)MathF.Floor(at.X / TileSize), (int)MathF.Floor(at.Y / TileSize));

    private static ulong Add(ulong hash, int value)
    {
        uint bits = unchecked((uint)value);
        for (int i = 0; i < 4; i++)
        {
            hash = unchecked((hash ^ ((bits >> (i * 8)) & 0xFFU)) * Fnv1a64.Prime);
        }

        return hash;
    }
}
