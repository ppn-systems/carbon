// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain.Marks;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Maps.Biomes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Ground marks grow in patches with bare ground between, each at a place of its own (prompt 285, D2).</summary>
public sealed class GroundMarksTests
{
    private const int Span = 120;
    private const int Variants = 3;

    [Fact]
    public void Ground_marks_stand_at_different_places_within_their_tiles()
    {
        HeroArt.Library.TryGetBiome((byte)BiomeKind.LushPlains, out CompiledBiomeArt? plains).Should().BeTrue();
        List<Vector2> drifts = [.. Marks(14).Values
            .Where(m => m.Variant == 0 && !m.Mirrored)
            .Select(m => GroundMarks.Drift(plains!.Details.Variants[0], in m))];

        // One drawing lies at many places of its tile, and never leaves it.
        drifts.Distinct().Should().HaveCountGreaterThan(8);
        Vector2 low = new(float.MaxValue);
        Vector2 high = new(float.MinValue);
        foreach (CompiledVectorShape shape in plains!.Details.Variants[0])
        {
            shape.Grow(ref low, ref high);
        }

        drifts.Should().OnlyContain(d => low.X + d.X >= 0f && high.X + d.X <= 32f && low.Y + d.Y >= 0f && high.Y + d.Y <= 32f);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(14)]
    [InlineData(26)]
    public void Ground_marks_are_never_more_than_one_tile_in_the_chance_would_give(int chance) =>
        Marks(chance).Count.Should().BeInRange(1, chance * Span * Span / 100);

    [Fact]
    public void Ground_marks_form_patches_of_three_to_seven_of_one_kind_two_bare_tiles_apart()
    {
        Dictionary<(int X, int Y), GroundMark> marks = Marks(14);
        List<List<(int X, int Y)>> patches = [.. marks.Keys
            .GroupBy(p => (Floor(p.X), Floor(p.Y)))
            .Select(g => g.ToList())];

        foreach (List<(int X, int Y)> patch in patches)
        {
            // A patch cut by the edge of the sample may hold fewer.
            if (patch.All(p => Inside(p.X) && Inside(p.Y)))
            {
                patch.Count.Should().BeInRange(3, 7);
            }

            patch.Select(p => marks[p].Variant).Distinct().Should().ContainSingle();
        }

        foreach ((int X, int Y) a in marks.Keys)
        {
            foreach ((int X, int Y) b in marks.Keys)
            {
                if ((Floor(a.X), Floor(a.Y)) != (Floor(b.X), Floor(b.Y)))
                {
                    Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)).Should().BeGreaterThan(2, $"{a} and {b} are of two patches");
                }
            }
        }
    }

    private static bool Inside(int tile) => Math.Abs(tile) < (Span / 2) - GroundMarks.Cell;

    private static int Floor(int tile) => (int)MathF.Floor((float)tile / GroundMarks.Cell);

    private static Dictionary<(int X, int Y), GroundMark> Marks(int chance)
    {
        Dictionary<(int X, int Y), GroundMark> marks = [];
        for (int y = -Span / 2; y < Span / 2; y++)
        {
            for (int x = -Span / 2; x < Span / 2; x++)
            {
                if (GroundMarks.TryGet(x, y, Variants, chance, out GroundMark mark))
                {
                    marks[(x, y)] = mark;
                }
            }
        }

        return marks;
    }
}
