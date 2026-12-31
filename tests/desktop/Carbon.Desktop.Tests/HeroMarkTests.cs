// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Vertices;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The hero's arrow points where the hero faces (prompt 284 D5).</summary>
public sealed class HeroMarkTests
{
    private static readonly Vector2 s_centre = new(100f, 100f);

    [Theory]
    [InlineData(3f, 0f, 1f, 0f)]
    [InlineData(0f, -1f, 0f, -1f)]
    [InlineData(-1f, 0f, -1f, 0f)]
    [InlineData(0f, 0f, 0f, 1f)] // no facing yet: south, like the idle character
    public void Draw_Facing_TheNarrowTipIsAhead(float facingX, float facingY, float aheadX, float aheadY)
    {
        Vector2 ahead = new(aheadX, aheadY);
        Vector2 side = new(-aheadY, aheadX);
        List<Vector2> ember = [];
        using GeometryCapture capture = new();
        foreach (VertexColor vertex in capture.Draw(batch => HeroMark.Draw(batch, s_centre, new Vector2(facingX, facingY), HeroMark.WorldMapSize)))
        {
            if (vertex.Color == HeroMark.Ember.PackedValue || vertex.Color == HeroMark.EmberLit.PackedValue)
            {
                ember.Add(new Vector2(Vector2.Dot(vertex.Position - s_centre, ahead), Vector2.Dot(vertex.Position - s_centre, side)));
            }
        }

        ember.Should().NotBeEmpty();
        Width(ember, front: true).Should().BeLessThan(Width(ember, front: false));
    }

    // How wide the arrow is within a cell of its front or of its back.
    private static float Width(List<Vector2> points, bool front)
    {
        float end = front ? float.MinValue : float.MaxValue;
        foreach (Vector2 point in points)
        {
            end = front ? MathF.Max(end, point.X) : MathF.Min(end, point.X);
        }

        float min = float.MaxValue;
        float max = float.MinValue;
        foreach (Vector2 point in points)
        {
            if (MathF.Abs(point.X - end) <= 2f)
            {
                min = MathF.Min(min, point.Y);
                max = MathF.Max(max, point.Y);
            }
        }

        return max - min;
    }
}
