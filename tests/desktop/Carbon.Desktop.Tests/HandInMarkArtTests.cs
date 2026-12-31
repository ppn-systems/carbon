// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Desktop.Hud.Activities.Bounties.Rendering;
using Carbon.Desktop.Hud.Activities.Quests.Presentation;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The marks of a hand-in lie over a figure, and the art layer is laid over the sharp shapes (ADR-188 D3): a mark drawn
/// sharp would be hidden by a large creature.
/// </summary>
public sealed class HandInMarkArtTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());

    public HandInMarkArtTests() => _device.SetViewport(0, 0, 1280, 720);

    public void Dispose() => _device.Dispose();

    [Fact]
    public void TheWaxSeal_IsDrawnOnTheArtGrid() =>
        this.SharpVertices(static batch =>
        {
            ThingStageStyle style = new(default, default, false, false);
            StageMoment moment = HandInMoment.Look(0f, 0.5f, in style);
            BountyStagePainter.Seal(batch, BountyTier.Iron, new Vector2(300f, 300f), in moment);
        }).Should().Be(0);

    [Fact]
    public void TheDoneStamp_IsDrawnOnTheArtGrid() =>
        this.SharpVertices(static batch => QuestStamp.Mark(batch, new RectangleF(100f, 100f, 90f, 36f), 1f)).Should().Be(0);

    // With no grid the same mark is sharp, so the zero above is the scope's doing.
    [Fact]
    public void WithoutAGrid_TheStampIsDrawnAsItAlwaysWas() =>
        this.SharpVertices(static batch => QuestStamp.Mark(batch, new RectangleF(100f, 100f, 90f, 36f), 1f), pixel: 0).Should().BeGreaterThan(0);

    private int SharpVertices(Action<GeometryBatch> draw, int pixel = 3)
    {
        using GeometryBatch batch = new(_device) { ArtPixelSize = pixel };
        batch.Begin();
        draw(batch);
        int count = batch.PendingVertices.Length;
        batch.End();
        return count;
    }
}
