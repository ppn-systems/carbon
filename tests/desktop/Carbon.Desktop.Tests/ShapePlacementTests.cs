// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.Intrinsics;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Where a shape's points land, asked one at a time and four at a time.</summary>
public sealed class ShapePlacementTests
{
    [Theory]
    [InlineData(0f, 0f, 1f)]
    [InlineData(0.7f, 0f, -1.3f)]
    [InlineData(-1.9f, 0.4f, 0.6f)]
    [InlineData(0.2f, -2.2f, 2.1f)]
    public void Place_FourPoints_LandToTheBitWhereEachLandsAlone(float turn, float tilt, float scaleX)
    {
        // Arrange
        BonePose bone = new() { Dx = 1.7f, Dy = -3.1f, RotRad = turn, TiltRadians = tilt, ScaleX = 0.93f, ScaleY = 1.11f };
        ShapePlacement at = new(new Vector2(4.3f, -12.7f), in bone, new Vector2(1034.6f, -877.3f), scaleX, 1.4f);
        Random random = new(11);

        for (int i = 0; i < 200; i++)
        {
            Vector2[] points = new Vector2[4];
            for (int k = 0; k < points.Length; k++)
            {
                points[k] = new Vector2((random.NextSingle() * 80f) - 40f, (random.NextSingle() * 80f) - 40f);
            }

            // Act
            (Vector128<float> x, Vector128<float> y) = at.Place(
                Vector128.Create(points[0].X, points[1].X, points[2].X, points[3].X),
                Vector128.Create(points[0].Y, points[1].Y, points[2].Y, points[3].Y));

            // Assert
            for (int k = 0; k < points.Length; k++)
            {
                new Vector2(x.GetElement(k), y.GetElement(k)).Should().Be(at.Place(points[k]));
            }
        }
    }
}
