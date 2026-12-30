// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Characters.Face;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A face turns with its head (ADR-206 D2): at each quarter it is the upright face, turned.</summary>
public sealed class FaceTurnTests
{
    // One art pixel, on a grid the origin lies on.
    private const float Pixel = 1f;
    private static readonly Vector2 s_origin = new(200f, 200f);
    private static readonly CompiledVectorRig s_rig = HeroArt.Rig("base_hero.cvg.json");

    [Theory]
    [InlineData(0, 0)] // Open, Rest
    [InlineData(1, 0)] // Half, Rest
    [InlineData(2, 0)] // Closed, Rest
    [InlineData(3, 2)] // Squint, ChewOpen
    public void Face_AtEachQuarter_IsTheUprightOneTurned(int eyes, int mouth)
    {
        FaceExpression expression = new((EyeState)eyes, (MouthState)mouth);
        Vector2[] upright = Corners(0, expression);

        for (int quarter = 1; quarter < 4; quarter++)
        {
            Matrix3x2 turn = Matrix3x2.CreateRotation(quarter * MathF.PI / 2f, s_origin);
            Vector2[] expected = [.. upright.Select(corner => Vector2.Transform(corner, turn))];

            // The middle the face turns about is snapped to the grid: the whole face may shift by under a pixel.
            Vector2[] turned = Corners(quarter, expression);
            Vector2 shift = Mean(turned) - Mean(expected);
            shift.Length().Should().BeLessThan(1.5f * Pixel);
            turned.Should().HaveSameCount(expected);
            foreach (Vector2 corner in expected)
            {
                turned.Should().Contain(other => Vector2.Distance(other, corner) < 1.5f * Pixel, $"quarter {quarter} has {corner}");
            }
        }
    }

    // Downed and asleep on the ground, the head turns by its bone and about the neck, mirrored too.
    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void Face_OfAHeadTurnedByItsBone_TurnsWithIt(float side)
    {
        FaceExpression shut = new(EyeState.Closed, MouthState.Rest);
        BonePose bone = BonePose.Identity;
        Vector2[] upright = Corners(bone, side, shut);
        bone.RotRad = MathF.PI / 2f;

        Vector2[] turned = Corners(bone, side, shut);

        Vector2 neck = s_origin + new Vector2(0f, s_rig.GetBonePivot(VectorBoneId.Head).Y);
        Matrix3x2 turn = Matrix3x2.CreateRotation(side * MathF.PI / 2f, neck);
        Vector2[] expected = [.. upright.Select(corner => Vector2.Transform(corner, turn))];
        Vector2 shift = Mean(turned) - Mean(expected);
        shift.Length().Should().BeLessThan(1.5f * Pixel);
        turned.Should().HaveSameCount(expected);
        foreach (Vector2 corner in expected)
        {
            turned.Should().Contain(other => Vector2.Distance(other, corner) < 1.5f * Pixel);
        }
    }

    // Whatever cell the head falls in, each lid lies on the pixels nearest to its eye and the mouth to its mouth: the
    // blush and the rest of the head are rasterised from the same places.
    [Theory]
    [InlineData(0.1f, 0.2f)]
    [InlineData(0.3f, 0.45f)]
    [InlineData(0.55f, 0.7f)]
    [InlineData(0.8f, 0.95f)]
    public void Face_OffTheGrid_LiesWhereTheHeadHasItsEyesAndMouth(float x, float y)
    {
        Vector2 origin = s_origin + new Vector2(x, y);
        FaceExpression expression = new(EyeState.Closed, MouthState.ChewOpen);
        for (int quarter = 0; quarter < 4; quarter++)
        {
            BonePose head = BonePose.Identity;
            head.TiltRadians = quarter * MathF.PI / 2f;
            Matrix3x2 turn = Matrix3x2.CreateRotation(head.TiltRadians);

            using HeadlessGeometry geometry = new(Pixel);
            FaceRenderer.Draw(geometry.Batch, s_rig, in head, origin, 1f, 1f, isSouth: true, isSide: false, CharacterPalette.Default, 0f, expression);

            Vector2[] corners = Positions(geometry.Vertices);
            Vector2[] places = [new(-2.5f, -26f), new(2.5f, -26f), new(0f, -23.2f)];
            foreach (Vector2 place in places)
            {
                Vector2 truly = origin + Vector2.Transform(place, turn);
                Enumerable.Range(0, corners.Length / 4)
                    .Select(rect => Mean(corners[(rect * 4)..((rect * 4) + 4)]))
                    .Should().Contain(
                        middle => MathF.Abs(middle.X - truly.X) <= 0.51f && MathF.Abs(middle.Y - truly.Y) <= 0.51f,
                        $"quarter {quarter} has something at {place}");
            }
        }
    }

    [Fact]
    public void Bands_AlongATurnedAxis_AreTheUprightOnesTurned()
    {
        Vector2[] square = [new(-4f, -4f), new(4f, -4f), new(4f, 4f), new(-4f, 4f)];

        Vector2[] upright = Banded(square, Vector2.UnitY);
        Vector2[] onItsSide = Banded(square, -Vector2.UnitX);

        // A quarter clockwise: what was below is to the left.
        Matrix3x2 turn = Matrix3x2.CreateRotation(MathF.PI / 2f);
        onItsSide.Should().HaveSameCount(upright);
        foreach (Vector2 corner in upright)
        {
            onItsSide.Should().Contain(other => Vector2.Distance(other, Vector2.Transform(corner, turn)) < 0.01f);
        }
    }

    private static Vector2[] Banded(Vector2[] polygon, Vector2 down)
    {
        using HeadlessGeometry geometry = new();
        TurnedBands.Fill(geometry.Batch, polygon, down, new TurnedBands.Colours(ColorRgba.White, ColorRgba.White, ColorRgba.White), 0.25f);
        return Positions(geometry.Vertices);
    }

    private static Vector2 Mean(IReadOnlyCollection<Vector2> points) =>
        points.Aggregate(Vector2.Zero, (sum, point) => sum + point) / points.Count;

    private static Vector2[] Corners(int quarter, FaceExpression expression)
    {
        BonePose head = BonePose.Identity;
        head.TiltRadians = quarter * MathF.PI / 2f;
        return Corners(head, 1f, expression);
    }

    private static Vector2[] Corners(BonePose head, float sx, FaceExpression expression)
    {
        using HeadlessGeometry geometry = new(Pixel);
        FaceRenderer.Draw(geometry.Batch, s_rig, in head, s_origin, sx, 1f, isSouth: true, isSide: false, CharacterPalette.Default, 0f, expression);
        return Positions(geometry.Vertices);
    }

    private static Vector2[] Positions(ReadOnlySpan<VertexColor> vertices)
    {
        Vector2[] corners = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            corners[i] = vertices[i].Position;
        }

        return corners;
    }
}
