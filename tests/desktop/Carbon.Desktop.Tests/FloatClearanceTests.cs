// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Rendering.World.Fishing.Painters;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Vertices;
using Carbon.Items.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Prompt 384: a cast up the screen draws nothing over the angler's head.</summary>
public sealed class FloatClearanceTests
{
    private const uint Minnow = 374U;

    private static readonly Vector2 s_fisher = new(400f, 400f);

    private static readonly (FishingPhase Phase, float Age)[] s_moments =
    [
        (FishingPhase.Waiting, 0.6f), (FishingPhase.Waiting, 1.8f), (FishingPhase.Bite, 0.2f),
        (FishingPhase.Bite, 0.4f), (FishingPhase.Fighting, 0.5f),
    ];

    [Theory]
    [InlineData(FishingPhase.Waiting, 0.6f)]
    [InlineData(FishingPhase.Waiting, 1.8f)]
    [InlineData(FishingPhase.Bite, 0.2f)]
    [InlineData(FishingPhase.Caught, 0.12f)]
    [InlineData(FishingPhase.Fighting, 0.5f)]
    public void A_cast_up_the_screen_draws_nothing_over_the_head(FishingPhase phase, float age)
    {
        CastStage stage = new(s_fisher, s_fisher + new Vector2(0f, -40f));
        CastScene scene = stage.After(phase, age, Minnow);
        using HeadlessGeometry geometry = new(1.5f);

        FishingPresenter.Draw(geometry.Batch, HeroArt.Library, in scene, s_fisher + new Vector2(23f, -20f), s_fisher, ItemRarity.Common);
        FishingPresenter.DrawBiteMark(geometry.Batch, in scene, s_fisher);

        geometry.VertexCount.Should().BePositive();
        OverTheHead(geometry).Should().Be(0);
    }

    // Beside the head, out to where the widest thing on the water just reaches it, once the float is down.
    [Theory]
    [InlineData(16f, -30f)]
    [InlineData(-18f, -30f)]
    [InlineData(24f, -24f)]
    [InlineData(-30f, -36f)]
    [InlineData(34f, -28f)]
    public void A_cast_beside_the_head_draws_nothing_over_it(float dx, float dy)
    {
        CastStage stage = new(s_fisher, s_fisher + new Vector2(dx, dy));
        using HeadlessGeometry geometry = new(1.5f);

        foreach ((FishingPhase phase, float age) in s_moments)
        {
            CastScene scene = stage.After(phase, age, Minnow);
            FishingPresenter.Draw(geometry.Batch, HeroArt.Library, in scene, s_fisher + new Vector2(23f, -20f), s_fisher, ItemRarity.Common);
            OverTheHead(geometry).Should().Be(0, "{0} {1} seconds in", phase, age);
        }
    }

    [Theory]
    [InlineData(40f, 0f)]
    [InlineData(-40f, 0f)]
    [InlineData(0f, 30f)]
    [InlineData(0f, -96f)]
    public void A_float_that_covers_nobody_is_drawn_where_it_was_thrown(float dx, float dy)
    {
        CastStage stage = new(s_fisher, s_fisher + new Vector2(dx, dy));
        CastScene scene = stage.After(FishingPhase.Waiting, 1.8f);

        HeadClearance.Of(in scene, s_fisher).Water.Should().Be(scene.Water);
    }

    // Triangles that reach into the box of the head.
    private static int OverTheHead(HeadlessGeometry geometry)
    {
        ReadOnlySpan<VertexColor> vertices = geometry.Vertices;
        ReadOnlySpan<ushort> indices = geometry.Indices;
        int over = 0;
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            Vector2 a = vertices[indices[i]].Position;
            Vector2 b = vertices[indices[i + 1]].Position;
            Vector2 c = vertices[indices[i + 2]].Position;
            Vector2 low = Vector2.Min(a, Vector2.Min(b, c));
            Vector2 high = Vector2.Max(a, Vector2.Max(b, c));
            if (high.X > s_fisher.X - FisherFigure.HalfWidth && low.X < s_fisher.X + FisherFigure.HalfWidth &&
                high.Y > s_fisher.Y - FisherFigure.HeadTop && low.Y < s_fisher.Y - FisherFigure.Chin)
            {
                over++;
            }
        }

        return over;
    }
}
