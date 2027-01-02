// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What is left of a prop that is not a tree lies flat, so nobody takes it for a stump to strike (prompt 451).</summary>
public sealed class PropRemnantTests
{
    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!);

    [Fact]
    public void The_remnant_of_a_prop_that_is_not_a_tree_is_lower_than_every_stump()
    {
        float lowestStump = Enum.GetValues<MapPropKind>().Where(MapProp.IsTree).Min(TallestPieceOfRemnant);
        List<string> standing = [];
        foreach (MapPropKind kind in Enum.GetValues<MapPropKind>().Where(kind => kind != MapPropKind.None && !MapProp.IsTree(kind)))
        {
            float height = TallestPieceOfRemnant(kind);
            if (height >= lowestStump)
            {
                standing.Add($"{kind}: a piece {height} tall, the lowest stump has one {lowestStump} tall");
            }
        }

        lowestStump.Should().BeGreaterThan(0f, "every tree leaves a stump to measure against");
        standing.Should().BeEmpty();
    }

    // The height in design units of the tallest opaque shape any palette of the remnant draws; the shadow is not opaque.
    private static float TallestPieceOfRemnant(MapPropKind kind)
    {
        s_art.TryGetProp((byte)kind, out CompiledPropArt? art).Should().BeTrue($"{kind} has art");
        float tallest = 0f;
        foreach (CompiledVectorShape shape in art!.RemnantVariants.SelectMany(variant => variant).Where(s => s.Color.A == byte.MaxValue))
        {
            Vector2 min = new(float.MaxValue);
            Vector2 max = new(float.MinValue);
            shape.Grow(ref min, ref max);
            tallest = MathF.Max(tallest, max.Y - min.Y);
        }

        return tallest;
    }
}
