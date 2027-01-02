// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Biomes;
using Carbon.App.VectorArt.Compiled;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The art of the land below the mines (prompt 464): four grounds, twenty props and the two ways. It is drawn by number,
/// ahead of the enums that will name it, so these tests reach it by number and hold it to what the named art is held to.
/// </summary>
public sealed class LandBelowArtTests
{
    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!);

    /// <summary>The twenty props, five a region in the order of the regions.</summary>
    internal static readonly byte[] Props = [.. Enumerable.Range(47, 20).Select(n => (byte)n)];

    /// <summary>The grounds of the four regions.</summary>
    internal static readonly byte[] Biomes = [16, 17, 18, 19];

    /// <summary>The way down and the way up.</summary>
    internal static readonly byte[] Structures = [88, 89];

    // The first prop of each region, the ones a hand takes something from, and the one prop that gives no light.
    private static readonly byte[] s_tall = [47, 52, 57, 62];
    private static readonly byte[] s_gathered = [51, 56, 61, 66];
    private const byte ShellHeap = 55;

    [Fact]
    public void Every_number_of_the_land_below_has_its_art()
    {
        Props.Where(n => !s_art.TryGetProp(n, out _)).Should().BeEmpty();
        Biomes.Where(n => !s_art.TryGetBiome(n, out _)).Should().BeEmpty();
        Structures.Where(n => !s_art.TryGetStructure(n, out _)).Should().BeEmpty();
    }

    [Fact]
    public void Every_region_has_a_ground_of_several_tones_and_a_rock_of_its_own()
    {
        List<CompiledBiomeArt> regions = [.. Biomes.Select(Biome)];
        foreach (CompiledBiomeArt region in regions)
        {
            region.Ground.Surface.Colors.Distinct().Count().Should().BeGreaterThanOrEqualTo(3, "{0} is not one flat colour", region.Id);
            region.Ground.DecalLayers.Should().NotBeEmpty("{0} has decals of its own", region.Id);
            region.Details.Variants.Length.Should().BeGreaterThanOrEqualTo(3, "{0} has micro-details", region.Id);
        }

        regions.Select(r => r.Cliff.Base).Should().OnlyHaveUniqueItems("each region has its own rock");
        regions.Select(r => r.Ground.Color).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Every_prop_stands_on_its_shadow_and_its_foot_is_its_lowest_solid_point()
    {
        foreach (byte number in Props)
        {
            CompiledPropArt art = Prop(number);
            foreach (CompiledVectorShape[] shapes in art.GroundBodies.SelectMany(form => form))
            {
                shapes[0].Kind.Should().Be(VectorShapeKind.Ellipse, "{0} starts with its shadow", art.Id);
                shapes[0].Color.A.Should().BeLessThan(byte.MaxValue);
                PropBody measured = PropBody.Measure(shapes);
                float lowest = MathF.Max(0f, Bounds(shapes.Skip(measured.FirstSolid)).Max.Y);
                measured.Foot.Should().BeApproximately(lowest, 0.01f, "{0} leans and falls about its foot", art.Id);
            }
        }
    }

    [Fact]
    public void The_first_prop_of_each_region_towers_over_the_rest_of_it()
    {
        foreach (byte first in s_tall)
        {
            float tall = Height(first);
            tall.Should().BeGreaterThan(60f, "{0} stands far over a hero", Prop(first).Id);
            for (byte other = (byte)(first + 1); other < first + 5; other++)
            {
                Height(other).Should().BeLessThan(tall, "{0} is the landmark, not {1}", Prop(first).Id, Prop(other).Id);
            }
        }
    }

    [Fact]
    public void Every_prop_comes_in_more_than_one_look_and_what_glows_gives_light()
    {
        foreach (byte number in Props)
        {
            CompiledPropArt art = Prop(number);
            art.GroundBodies.Sum(form => form.Length).Should().BeGreaterThanOrEqualTo(2, "{0} is not one picture", art.Id);
            if (number != ShellHeap)
            {
                art.Light.Should().NotBeNull("{0} glows", art.Id);
            }
        }
    }

    [Fact]
    public void A_gathered_prop_leaves_something_lower_than_every_stump()
    {
        float lowestStump = Enum.GetValues<MapPropKind>().Where(MapProp.IsTree).Min(kind => TallestPieceOfRemnant((byte)kind));
        foreach (byte number in s_gathered)
        {
            TallestPieceOfRemnant(number).Should().BeInRange(float.Epsilon, lowestStump - 0.01f, "{0} lies flat once taken", Prop(number).Id);
        }
    }

    [Fact]
    public void No_prop_of_the_land_below_is_another_in_solid_black()
    {
        List<byte> others = [.. Enumerable.Range(1, byte.MaxValue).Select(n => (byte)n).Where(n => s_art.TryGetProp(n, out _))];
        Dictionary<byte, HashSet<(int, int)>> black = others.ToDictionary(n => n, n => Black(Prop(n).GroundBodies[0][0]));

        List<string> alike = [];
        foreach (byte mine in Props)
        {
            foreach (byte other in others.Where(n => n != mine))
            {
                int shared = black[mine].Count(black[other].Contains);
                int either = black[mine].Count + black[other].Count - shared;
                if (either - shared <= either / 8)
                {
                    alike.Add($"{Prop(mine).Id} and {Prop(other).Id}");
                }
            }
        }

        alike.Should().BeEmpty();
    }

    private static CompiledPropArt Prop(byte number)
    {
        s_art.TryGetProp(number, out CompiledPropArt? art).Should().BeTrue($"prop {number} has art");
        return art!;
    }

    private static CompiledBiomeArt Biome(byte number)
    {
        s_art.TryGetBiome(number, out CompiledBiomeArt? art).Should().BeTrue($"biome {number} has art");
        return art!;
    }

    private static (Vector2 Min, Vector2 Max) Bounds(IEnumerable<CompiledVectorShape> shapes)
    {
        Vector2 min = new(float.MaxValue);
        Vector2 max = new(float.MinValue);
        foreach (CompiledVectorShape shape in shapes)
        {
            shape.Grow(ref min, ref max);
        }

        return (min, max);
    }

    // How high over its origin the solid part of a prop reaches, in design units.
    private static float Height(byte number) =>
        -Bounds(Prop(number).GroundBodies[0][0].Where(s => s.Color.A == byte.MaxValue)).Min.Y;

    private static float TallestPieceOfRemnant(byte number) => Prop(number).RemnantVariants
        .SelectMany(variant => variant)
        .Where(s => s.Color.A == byte.MaxValue)
        .Select(s => Bounds([s]))
        .Select(b => b.Max.Y - b.Min.Y)
        .DefaultIfEmpty(0f)
        .Max();

    // The half units the opaque shapes cover: what is left of a prop with no colour to go by. Polygons, ovals and rods,
    // since a prop of stalks and beads has hardly a polygon.
    private static HashSet<(int, int)> Black(CompiledVectorShape[] shapes)
    {
        HashSet<(int, int)> cells = [];
        foreach (CompiledVectorShape shape in shapes.Where(s => s.Color.A == byte.MaxValue))
        {
            (Vector2 min, Vector2 max) = Bounds([shape]);
            if (shape.Kind == VectorShapeKind.Ellipse)
            {
                float reach = MathF.Max(shape.P1.X, shape.P1.Y);
                (min, max) = (shape.P0 - new Vector2(reach), shape.P0 + new Vector2(reach));
            }

            for (int x = (int)MathF.Floor(min.X * 2f); x <= (int)MathF.Ceiling(max.X * 2f); x++)
            {
                for (int y = (int)MathF.Floor(min.Y * 2f); y <= (int)MathF.Ceiling(max.Y * 2f); y++)
                {
                    if (Covers(shape, new Vector2((x * 0.5f) + 0.25f, (y * 0.5f) + 0.25f)))
                    {
                        _ = cells.Add((x, y));
                    }
                }
            }
        }

        return cells;
    }

    private static bool Covers(CompiledVectorShape shape, Vector2 at)
    {
        if (shape.Kind == VectorShapeKind.Polygon && shape.PolygonPoints is { } points)
        {
            int turns = 0;
            for (int i = 0; i < points.Length; i++)
            {
                Vector2 edge = points[(i + 1) % points.Length] - points[i];
                Vector2 to = at - points[i];
                turns += (edge.X * to.Y) - (edge.Y * to.X) > 0f ? 1 : -1;
            }

            return Math.Abs(turns) == points.Length;
        }

        if (shape.Kind == VectorShapeKind.Ellipse)
        {
            Vector2 local = Vector2.Transform(at - shape.P0, Matrix3x2.CreateRotation(-shape.RotRad)) / shape.P1;
            return local.LengthSquared() <= 1f;
        }

        if (shape.Kind is VectorShapeKind.Capsule or VectorShapeKind.Line)
        {
            Vector2 along = shape.P1 - shape.P0;
            float t = Math.Clamp(Vector2.Dot(at - shape.P0, along) / MathF.Max(along.LengthSquared(), 1e-4f), 0f, 1f);
            return Vector2.Distance(at, shape.P0 + (along * t)) <= shape.Thickness * 0.5f;
        }

        return false;
    }
}
