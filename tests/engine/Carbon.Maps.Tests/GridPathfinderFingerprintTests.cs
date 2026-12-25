// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using Carbon.Maps.Navigation;
using Carbon.Primitives.Hashing;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// Golden fingerprint of many searches over rough grids: every status, every path and every move cost asked, in order, so
/// the order of expansion and of equal nodes is held, as are searches that end at their limit or with a buffer too small.
/// </summary>
public sealed class GridPathfinderFingerprintTests
{
    private const int Searches = 600;

    [Fact]
    public void FindPath_ManyRoughGrids_MatchesTheGoldenFingerprint()
    {
        DeterministicRandom rng = new(20260725UL);
        ulong hash = Fnv1a64.OffsetBasis;
        int[] seen = new int[Enum.GetValues<PathSearchStatus>().Length];
        GridPathfinder[] pathfinders = [new(32), new(256), new(2048)];
        Span<(int X, int Y)> buffer = stackalloc (int X, int Y)[256];

        for (int n = 0; n < Searches; n++)
        {
            RoughGrid grid = new(rng.NextULong(), n % 3 == 0);
            (int X, int Y) start = (rng.NextInt(-12, 13), rng.NextInt(-12, 13));
            (int X, int Y) goal = (rng.NextInt(-12, 13), rng.NextInt(-12, 13));
            Span<(int X, int Y)> target = n % 7 == 0 ? buffer[..rng.NextInt(0, 6)] : buffer;
            int? cap = n % 5 == 0 ? rng.NextInt(0, 60) : null;

            PathSearchStatus status = pathfinders[n % 3].FindPath(grid, start, goal, target, out int length, cap);

            seen[(int)status]++;
            hash = Append(hash, (int)status);
            hash = Append(hash, length);
            foreach ((int x, int y) in target[..length])
            {
                hash = Append(Append(hash, x), y);
            }

            hash = Append(Append(hash, unchecked((int)grid.Asked)), unchecked((int)(grid.Asked >> 32)));
        }

        seen.Should().OnlyContain(count => count > 0, "every way a search can end must be in the fingerprint");
        hash.Should().Be(3524516609196361138UL);
    }

    private static ulong Append(ulong hash, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        return Fnv1a64.Append(hash, bytes);
    }

    // Blocked tiles and uneven costs from a seed; the uniform kind has many nodes of equal cost.
    private sealed class RoughGrid(ulong seed, bool uniform) : ITileWalkabilityGrid
    {
        private static readonly float[] s_costs = [1f, 1f, 1.25f, 2f, 3.5f, float.PositiveInfinity, 0f];

        public ulong Asked { get; private set; } = Fnv1a64.OffsetBasis;

        public TileWalkability GetWalkability(int worldTileX, int worldTileY) =>
            this.IsWalkable(worldTileX, worldTileY) ? TileWalkability.WalkableNormal : TileWalkability.Impassable;

        public float GetMoveCost(int worldTileX, int worldTileY)
        {
            this.Asked = Append(Append(this.Asked, worldTileX), worldTileY);
            return uniform ? 1f : s_costs[(this.Roll(worldTileX, worldTileY) >> 8) % (ulong)s_costs.Length];
        }

        public bool IsWalkable(int worldTileX, int worldTileY) =>
            Math.Abs(worldTileX) <= 16 && Math.Abs(worldTileY) <= 16 && this.Roll(worldTileX, worldTileY) % 100 >= 22;

        public byte GetHeightLevel(int worldTileX, int worldTileY) => 0;

        public bool CanTraverse(int fromX, int fromY, int toX, int toY) =>
            this.IsWalkable(toX, toY) && this.IsWalkable(fromX, toY) && this.IsWalkable(toX, fromY);

        private ulong Roll(int x, int y)
        {
            DeterministicRandom rng = new(seed ^ ((ulong)(uint)x << 32) ^ (uint)y);
            return rng.NextULong();
        }
    }
}
