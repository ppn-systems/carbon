// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Text;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Primitives.Hashing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// Every line, plot, paved tile and sign of the village plans of four seeds over a 13x13 site window, recorded before the
/// planner was split (prompt 332). The window holds all four styles and sites whose first street layout was not kept
/// (seed 2 holds two: the swamp villages around the tiles -1770,-527 and 1765,1651).
/// </summary>
public sealed class VillagePlanFingerprintTests
{
    [Theory]
    [InlineData(1UL, 30, 11552271692597049143UL)]
    [InlineData(2UL, 36, 8838951604528275597UL)]
    [InlineData(777UL, 28, 3242570716700423920UL)]
    [InlineData(1337UL, 31, 17662068938639313252UL)]
    public void Plan_WholeVillages_MatchTheRecordedPlans(ulong seed, int villages, ulong fingerprint)
    {
        ProceduralWorldGenerator generator = SharedGenerators.ForSeed(seed);
        StringBuilder text = new();
        int count = 0;
        for (int sy = -6; sy <= 6; sy++)
        {
            for (int sx = -6; sx <= 6; sx++)
            {
                LandmarkLayout layout = generator.Landmarks.GetLayout(sx, sy);
                if (layout.Plots.IsEmpty)
                {
                    continue;
                }

                count++;
                Write(text, sx, sy, layout);
            }
        }

        (count, Fnv1a64.Hash(Encoding.UTF8.GetBytes(text.ToString()))).Should().Be((villages, fingerprint));
    }

    private static void Write(StringBuilder text, int sx, int sy, LandmarkLayout layout)
    {
        CultureInfo culture = CultureInfo.InvariantCulture;
        _ = text.Append(culture, $"site {sx},{sy}\n");
        foreach (LandmarkPath p in layout.Paths)
        {
            _ = text.Append(culture, $"path {Bits(p.X0)} {Bits(p.Y0)} {Bits(p.X1)} {Bits(p.Y1)} {Bits(p.Width)}\n");
        }

        foreach (VillagePlot p in layout.Plots)
        {
            _ = text.Append(culture, $"plot {p.Role} {p.Style} {p.OriginX},{p.OriginY} {p.Turns} {p.Width}x{p.Height} ");
            for (int y = 0; y < p.Template.Height; y++)
            {
                for (int x = 0; x < p.Template.Width; x++)
                {
                    _ = text.Append(p.Template.CellAt(x, y));
                }
            }

            _ = text.Append('\n');
        }

        foreach ((int x, int y) in layout.PavedTiles)
        {
            _ = text.Append(culture, $"paved {x},{y}\n");
        }

        foreach ((int x, int y) in layout.Signs)
        {
            _ = text.Append(culture, $"sign {x},{y}\n");
        }
    }

    private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);
}
