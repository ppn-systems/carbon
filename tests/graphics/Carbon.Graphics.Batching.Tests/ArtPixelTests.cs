// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Graphics.Batching.ArtPixels;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Batching.Tests;

/// <summary>What is drawn inside an art-pixel scope is painted on a grid of whole screen squares and laid back over the pass (ADR-188).</summary>
public sealed class ArtPixelTests : System.IDisposable
{
    private const int Width = 1281;
    private const int Height = 720;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());

    public ArtPixelTests() => _device.SetViewport(0, 0, Width, Height);

    public void Dispose() => _device.Dispose();

    [Fact]
    public void Grid_CoversTheWholeWindow_WithWholeSquares()
    {
        ArtPixelGrid grid = new(Width, Height, 3);

        grid.Columns.Should().Be(427);
        grid.Rows.Should().Be(240);
        (grid.Columns * grid.Cell).Should().BeGreaterThanOrEqualTo(Width);
    }

    [Fact]
    public void Grid_SnapsAPointToTheNearestCornerOfASquare()
    {
        ArtPixelGrid grid = new(1280, 720, 4);
        Matrix4x4 window = Camera.ScreenProjection.TopLeft(1280, 720);

        Vector2 snapped = grid.Snap(new Vector2(101.4f, 58.7f), in window);

        snapped.X.Should().BeApproximately(100f, 0.001f);
        snapped.Y.Should().BeApproximately(60f, 0.001f);
        grid.CellLength(in window).Should().BeApproximately(4f, 0.001f);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ASizeBelowTwo_DrawsAsBefore(int size)
    {
        using GeometryBatch batch = new(_device) { ArtPixelSize = size };

        IReadOnlyList<HeadlessGl.Draw> draws = Draws(() => Pass(batch, inScope: true));

        draws.Should().HaveCount(1);
        batch.MinLineThickness.Should().Be(0f);
    }

    [Fact]
    public void APassWithScopes_CostsAtMostTwoDrawsMore_HoweverManyScopes()
    {
        using GeometryBatch batch = new(_device) { ArtPixelSize = 3 };

        IReadOnlyList<HeadlessGl.Draw> draws = Draws(() =>
        {
            batch.Begin(transformMatrix: Camera.ScreenProjection.TopLeft(Width, Height));
            batch.FillRectangle(new RectangleF(0f, 0f, 10f, 10f), ColorRgba.Red);
            for (int i = 0; i < 4; i++)
            {
                using ArtPixelScope scope = batch.ArtPixels();
                batch.FillRectangle(new RectangleF(20f * i, 20f, 10f, 10f), ColorRgba.Red);
            }

            batch.End();
        });

        draws.Should().HaveCount(3, "the sharp shapes, the low-resolution picture and the quad that lays it");
    }

    [Fact]
    public void InsideAScope_ALineIsAtLeastOneSquareWide_AndAsBeforeOutside()
    {
        using GeometryBatch batch = new(_device) { ArtPixelSize = 4 };
        batch.Begin(transformMatrix: Camera.ScreenProjection.TopLeft(Width, Height));

        float inside;
        using (batch.ArtPixels())
        {
            inside = batch.MinLineThickness;
        }

        inside.Should().BeApproximately(4f, 0.001f);
        batch.MinLineThickness.Should().Be(0f);
        batch.End();
    }

    [Fact]
    public void AScopeLeftOpen_IsRefusedAtTheEndOfThePass()
    {
        using GeometryBatch batch = new(_device) { ArtPixelSize = 3 };
        batch.Begin(transformMatrix: Camera.ScreenProjection.TopLeft(Width, Height));
        _ = batch.ArtPixels();

        System.Action end = batch.End;

        end.Should().Throw<System.InvalidOperationException>();
    }

    [Fact]
    public void AFrameWithAScope_AllocatesNothing_OnceWarm()
    {
        using GeometryBatch batch = new(_device) { ArtPixelSize = 3 };

        AllocationResult frame = AllocationProbe.Measure(200, 50, _ => Pass(batch, inScope: true));

        frame.Bytes.Should().Be(0);
    }

    private static void Pass(GeometryBatch batch, bool inScope)
    {
        batch.Begin(transformMatrix: Camera.ScreenProjection.TopLeft(Width, Height));
        using (inScope ? batch.ArtPixels() : default)
        {
            batch.FillRectangle(new RectangleF(4f, 4f, 20f, 20f), ColorRgba.Red);
        }

        batch.End();
    }

    private static List<HeadlessGl.Draw> Draws(System.Action frame) => [.. HeadlessGl.CaptureDraws(frame).OfType<HeadlessGl.Draw>()];

    [Fact]
    public void BoundsSince_AMark_IsTheBoxAroundWhatCameAfterIt_AndDiscardSinceTakesThatBack()
    {
        using GeometryBatch batch = new(_device);
        batch.Begin();
        batch.FillRectangle(new RectangleF(0f, 0f, 4f, 4f), ColorRgba.White);
        int mark = batch.BeginVeil();
        batch.FillRectangle(new RectangleF(10f, 20f, 30f, 40f), ColorRgba.White);

        batch.BoundsSince(mark).Should().Be(new RectangleF(10f, 20f, 30f, 40f));

        batch.DiscardSince(mark);
        batch.PendingVertices.Length.Should().Be(4);
        batch.PendingIndices.Length.Should().Be(6);
        batch.End();
    }
}
