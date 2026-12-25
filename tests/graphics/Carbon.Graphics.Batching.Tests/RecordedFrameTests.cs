// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Batching.Tests.Fakes;
using Carbon.Graphics.OpenGL.Device;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Graphics.Batching.Tests;

/// <summary>
/// The triangles both batches hand the GPU for a scene that uses every way of drawing, against the recording of them:
/// positions, colours, texture coordinates, order and draw calls. A change of the picture is a change of the recording.
/// </summary>
public sealed class RecordedFrameTests
{
    private static readonly ColorRgba s_red = new(200, 30, 40);
    private static readonly ColorRgba s_green = new(30, 200, 40, 128);
    private static readonly ColorRgba s_blue = new(30, 40, 200, 0);

    private static readonly Vector2[] s_pentagon =
    [
        new(100f, 100f), new(140f, 96f), new(156f, 130f), new(124f, 160f), new(92f, 132f),
    ];

    [Fact]
    public void GeometryBatch_EveryShape_DrawsTheRecordedTriangles()
    {
        (FrameGl frame, GL gl) = FrameGl.Create();
        using GraphicsDevice device = new(gl);
        using GeometryBatch batch = new(device);

        batch.Begin();
        batch.DrawLine(new Vector2(1f, 2f), new Vector2(31f, 42f), s_red, 3f);
        batch.DrawLine(new Vector2(5f, 5f), new Vector2(5f, 5f), s_red);
        batch.FillRectangle(new RectangleF(10f, 20f, 30f, 40f), s_green);
        batch.FillTriangle(new Vector2(0f, 0f), new Vector2(10f, 0f), new Vector2(0f, 10f), s_blue);
        batch.FillTriangle(new Vector2(1f, 1f), new Vector2(9f, 1f), new Vector2(1f, 9f), s_red, s_green, s_blue);
        batch.DrawCircle(new Vector2(50f, 60f), 20f, s_red, 6, 2f);
        batch.DrawCircle(new Vector2(50f, 60f), 1f, s_green, 5, 6f);
        batch.FillCircle(new Vector2(70f, 30f), 12f, s_green, 7);
        batch.FillRadialGradient(new Vector2(80f, 80f), 16f, s_red, s_blue, 9, 0.5f);
        batch.FillConvexPolygon(s_pentagon, s_green);
        batch.FillConvexPolygon(s_pentagon.AsSpan(0, 2), s_green);
        batch.FillConvexPolygonBanded(s_pentagon, s_red, s_green, s_blue);
        batch.Flush();
        batch.MinLineThickness = 4f;
        batch.DrawLine(new Vector2(0f, 0f), new Vector2(20f, 0f), s_red, 1f);
        batch.DrawCircle(new Vector2(30f, 30f), 9f, s_red, 4, 1f);
        batch.End();

        Recording("geometry.txt", frame.Describe());
    }

    [Fact]
    public void GeometryBatch_MoreThanItHolds_SplitsAtTheSameShapes()
    {
        (FrameGl frame, GL gl) = FrameGl.Create();
        using GraphicsDevice device = new(gl);
        using GeometryBatch batch = new(device);

        batch.Begin();
        for (int i = 0; i < 9000; i++)
        {
            batch.FillRectangle(new RectangleF(i, 0f, 1f, 1f), s_red);
        }

        batch.Flush();
        for (int i = 0; i < 800; i++)
        {
            batch.FillRadialGradient(new Vector2(i, 0f), 4f, s_red, s_blue, 40);
        }

        batch.End();

        // Rectangles run out of vertices (32768 / 4); fans of 40 run out of indices (65536 / 120).
        frame.Draws.Select(static draw => draw.Vertices.Count).Should().Equal(49152, 4848, 65520, 30480);
    }

    [Fact]
    public void SpriteBatch_EveryWayToDraw_DrawsTheRecordedTriangles()
    {
        (FrameGl frame, GL gl) = FrameGl.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch batch = new(device);
        using FakeTexture first = new(frame, 7, 64, 32);
        using FakeTexture second = new(frame, 9, 16, 16);

        foreach (DepthSortMode mode in new[] { DepthSortMode.Immediate, DepthSortMode.YSorted })
        {
            batch.Begin(mode);
            batch.Draw(first, new RectangleF(10f, 200f, 128f, 64f));
            batch.Draw(first, new RectangleF(20f, 50f, 64f, 32f), s_red);
            batch.Draw(second, new Vector2(100f, 100f), null, s_green, 0f, Vector2.Zero, Vector2.One);
            batch.Draw(first, new Vector2(40f, 90f), new RectangleF(8f, 4f, 16f, 8f), s_blue, 0.5f, new Vector2(8f, 4f), new Vector2(2f, 3f));
            batch.Draw(second, new Vector2(5f, 5f), null, ColorRgba.White, 0f, Vector2.Zero, Vector2.One, footY: 500f);
            batch.Draw(first, new Vector2(6f, 6f), null, ColorRgba.White, 0f, Vector2.Zero, Vector2.One, footY: 500f);
            batch.End();
        }

        Recording("sprites.txt", frame.Describe());
    }

    [Fact]
    public void SpriteBatch_MoreThanItHolds_SplitsAtTheSameSprites()
    {
        (FrameGl frame, GL gl) = FrameGl.Create();
        using GraphicsDevice device = new(gl);
        using SpriteBatch batch = new(device);
        using FakeTexture texture = new(frame, 7, 8, 8);

        batch.Begin();
        for (int i = 0; i < 5000; i++)
        {
            batch.Draw(texture, new RectangleF(i, 0f, 1f, 1f));
        }

        batch.End();

        frame.Draws.Select(static draw => draw.Vertices.Count).Should().Equal(4096 * 6, 904 * 6);
        frame.Draws[1].Vertices[0].X.Should().Be(4096f);
    }

    private static void Recording(string name, string actual)
    {
        using Stream stream = typeof(RecordedFrameTests).Assembly.GetManifestResourceStream($"{typeof(RecordedFrameTests).Namespace}.Recorded.{name}")!;
        using StreamReader reader = new(stream);
        actual.Should().Be(reader.ReadToEnd());
    }
}
