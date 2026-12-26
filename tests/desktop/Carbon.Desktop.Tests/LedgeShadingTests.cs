// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Minimap.Land;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A step in the ground reads as a cliff, never as a road (prompt 307 D3).</summary>
public sealed class LedgeShadingTests
{
    private const byte Low = 1;
    private const byte High = 2;

    private static readonly ColorRgba s_grass = new(90, 150, 72, 255);

    public static TheoryData<int> Ledges => new() { 0, 1, 2, 3, 4, 5 };

    [Theory]
    [MemberData(nameof(Ledges))]
    public void A_ledge_is_never_brown_and_never_on_water(int side)
    {
        LedgeHeights around = side switch
        {
            0 => Heights(north: High),
            1 => Heights(west: High),
            2 => Heights(twoNorth: High),
            3 => Heights(twoWest: High),
            4 => Heights(south: 0),
            _ => Heights(east: 0),
        };
        for (int x = 0; x < 64; x++)
        {
            ColorRgba land = LedgeShading.Shade(s_grass, Low, in around, water: false, x, x / 3);
            (land.R / (float)land.G).Should().BeLessThan(s_grass.R / (float)s_grass.G * 1.15f, "the ground keeps its own hue");

            LedgeShading.Shade(s_grass, Low, in around, water: true, x, x / 3).Should().Be(s_grass, "water takes no lip and no shade");
        }
    }

    [Fact]
    public void Shade_AlongACliff_RunsATileFurtherEveryThreeToFiveTiles()
    {
        LedgeHeights second = Heights(twoNorth: High);
        int last = -1;
        int strokes = 0;
        for (int x = 0; x < 400; x++)
        {
            if (LedgeShading.Shade(s_grass, Low, in second, water: false, x, 9) != s_grass)
            {
                if (last >= 0)
                {
                    (x - last).Should().BeInRange(3, 5);
                }

                last = x;
                strokes++;
            }
        }

        strokes.Should().BeGreaterThan(80);
    }

    private static LedgeHeights Heights(byte north = Low, byte twoNorth = Low, byte west = Low, byte twoWest = Low, byte south = Low, byte east = Low) =>
        new(north, twoNorth, west, twoWest, south, east);
}
