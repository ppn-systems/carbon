// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Navigation;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class StraightRunTests
{
    private static readonly Vector2 s_from = new(80f, 80f);
    private static readonly Vector2 s_to = new(240f, 80f);

    [Fact]
    public void IsOpen_FlatDryGround_IsTrue() =>
        StraightRun.IsOpen(World(), s_from, s_to).Should().BeTrue();

    [Fact]
    public void IsOpen_AWallBetween_IsFalse()
    {
        ChunkWorld2D world = World();
        world.Buildings.ForcePlaceStructure(5, 2, StructureKind.StoneWall);

        StraightRun.IsOpen(world, s_from, s_to).Should().BeFalse();
    }

    [Fact]
    public void IsOpen_ALedgeBetween_IsFalse() =>
        StraightRun.IsOpen(World(heightAt: (x, _) => (byte)(x >= 5 ? 2 : 0)), s_from, s_to).Should().BeFalse();

    [Fact]
    public void IsOpen_DeepWaterBetween_IsFalse() =>
        StraightRun.IsOpen(World(biomeAt: (x, _) => x is >= 4 and <= 6 ? BiomeKind.DeepOcean : BiomeKind.LushPlains), s_from, s_to)
            .Should().BeFalse();

    private static ChunkWorld2D World(System.Func<int, int, byte>? heightAt = null, System.Func<int, int, BiomeKind>? biomeAt = null) =>
        CliffCollisionAlignmentTests.CreateWorld(heightAt ?? ((_, _) => 0), biomeAt);
}
