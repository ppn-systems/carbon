// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Maps.Streaming;
using Carbon.Physics.Obstacles;
using Carbon.Physics.Shapes;
using Carbon.Testing;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Holds a wide way to the three rays it stands for.</summary>
public sealed class WideWayTests
{
    private static readonly uint[] s_masks =
    [
        uint.MaxValue,
        uint.MaxValue & ~TerrainMask.DeepWater,
        TerrainMask.WaterBound(uint.MaxValue, 2, 5),
    ];

    [Theory]
    [InlineData("open-12345")]
    [InlineData("open-777")]
    [InlineData("cavern")]
    [InlineData("skyhaven")]
    [InlineData("village")]
    public void IsWayOpen_AnswersAsThreeRaysDo(string name)
    {
        (ChunkWorld2D world, List<Vector2> sites) = WorldCollisionRecordedRunTests.Build(name);
        Random random = new(404);
        int open = 0;
        int closed = 0;
        for (int i = 0; i < 20_000; i++)
        {
            Vector2 from = sites[random.Next(sites.Count)] + new Vector2(random.Next(-48, 48), random.Next(-48, 48));
            float angle = random.NextSingle() * MathF.Tau;
            Vector2 heading = i % 9 == 0 ? Vector2.UnitX : (i % 11 == 0 ? -Vector2.UnitY : new Vector2(MathF.Cos(angle), MathF.Sin(angle)));
            float length = i % 197 == 0 ? float.PositiveInfinity : random.NextSingle() * 320f;
            Vector2 shoulder = new Vector2(-heading.Y, heading.X) * (3f + (random.NextSingle() * 6f));
            uint mask = s_masks[i % s_masks.Length];
            Ray2D middle = new(from, heading, length);
            Ray2D left = new(from + shoulder, heading, length);
            Ray2D right = new(from - shoulder, heading, length);

            bool isOpen = !world.Physics.RaycastWay(in middle, mask, out _) &&
                !world.Physics.RaycastWay(in left, mask, out _) &&
                !world.Physics.RaycastWay(in right, mask, out _);

            Assert.True(isOpen == world.Physics.IsWayOpen(in middle, shoulder, mask), $"ray {i} from {from} along {heading} for {length}");
            open += isOpen ? 1 : 0;
            closed += isOpen ? 0 : 1;
        }

        Assert.True(open > 1_000 && closed > 1_000, $"{open} open and {closed} closed ways: too few of one to tell");
    }

    [Fact]
    public void IsWayOpen_ThroughAVillage_AllocatesNothing()
    {
        (ChunkWorld2D world, List<Vector2> sites) = WorldCollisionRecordedRunTests.Build("village");

        AllocationResult result = AllocationProbe.Measure(iterations: 4000, warmupIterations: 4000, i =>
        {
            Ray2D middle = new(sites[i % sites.Count], new Vector2(0.8f, 0.6f), 200f);
            _ = world.Physics.IsWayOpen(in middle, new Vector2(-3.6f, 4.8f), uint.MaxValue);
        });

        Assert.True(result.Bytes == 0, result.ToString());
    }
}
