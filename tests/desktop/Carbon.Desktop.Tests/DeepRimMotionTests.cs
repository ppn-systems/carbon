// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Numerics;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Rendering;
using Carbon.App.VectorArt.Rendering.Props;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The edge round a prop goes where its body goes, when it leans with the wind or is pressed by a blow.</summary>
public sealed class DeepRimMotionTests
{
    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory(TestMachine.Resources)!);

    [Theory]
    [InlineData(6f, 1f)]
    [InlineData(0f, 0.6f)]
    public void The_rim_moves_as_the_body_does(float swayX, float scaleY)
    {
        s_art.TryGetProp((byte)MapPropKind.LightReeds, out _).Should().BeTrue();
        MapProp prop = MapProp.Create(MapPropKind.LightReeds, new PropSite((0, 0), new Vector2(64f, 64f)), 12f, isSolid: true, default);

        Vector2 body = TopOf(in prop, rim: false, swayX, scaleY) - TopOf(in prop, rim: false, 0f, 1f);
        Vector2 rim = TopOf(in prop, rim: true, swayX, scaleY) - TopOf(in prop, rim: true, 0f, 1f);

        body.Length().Should().BeGreaterThan(2f, "the body moved");
        Vector2.Distance(rim, body).Should().BeLessThan(body.Length() * 0.5f);
    }

    // The mean place of the highest tenth of what is drawn.
    private static Vector2 TopOf(in MapProp prop, bool rim, float swayX, float scaleY)
    {
        using HeadlessGeometry geometry = new(1.5f);
        if (rim)
        {
            VectorPropRenderer.DrawRim(
                geometry.Batch, in prop, s_art, new PropRimShapes(), new PropMotion(Vector2.Zero, swayX, scaleY), new ColorRgba(255, 255, 255, 255));
        }
        else
        {
            VectorPropRenderer.DrawGround(geometry.Batch, in prop, s_art, Vector2.Zero, 0f, swayX, scaleY);
        }

        Vector2[] points = [.. geometry.Vertices.ToArray().Select(v => new Vector2(v.Position.X, v.Position.Y)).OrderBy(p => p.Y)];
        Vector2[] top = points[..(points.Length / 10)];
        return top.Aggregate(Vector2.Zero, (sum, p) => sum + p) / top.Length;
    }
}
