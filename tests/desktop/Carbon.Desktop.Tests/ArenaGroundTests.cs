// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Composition;
using Carbon.App.Rendering.World.Arenas;
using Carbon.App.VectorArt;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.OpenGL;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The duel's ring and the war's flags on the ground.</summary>
public sealed class ArenaGroundTests
{
    private const float Pixel = 1.5f;
    private const float Radius = 384f;
    private const float Frame = 1f / 60f;

    [Theory]
    [InlineData(0f, 0f, 384f)]
    [InlineData(1234.7f, -987.3f, 384f)]
    [InlineData(-55.1f, 20.9f, 128f)]
    public void Build_EveryCellOfTheRing_LiesWithinOneArtPixelOfTheRadius(float x, float y, float radius)
    {
        GroundRingShape shape = new();
        Vector2 centre = new(x, y);
        shape.Build(centre, radius, Pixel);

        HashSet<(int, int)> cells = [];
        bool[] segments = new bool[GroundRingShape.Segments];
        foreach (RingRun run in shape.Runs)
        {
            segments[run.Segment] = true;
            for (int column = run.Column; column < run.Column + run.Length; column++)
            {
                Vector2 middle = new((column + 0.5f) * Pixel, (run.Row + 0.5f) * Pixel);
                MathF.Abs(Vector2.Distance(middle, centre) - radius).Should().BeLessThanOrEqualTo(Pixel + 0.01f);
                cells.Add((column, run.Row)).Should().BeTrue("no cell is painted twice");
            }
        }

        segments.Should().AllBeEquivalentTo(true, "the circle is closed");
    }

    [Fact]
    public void Draw_CountingDown_LaysTheLineFromTheTwoFightersOutward()
    {
        using HeadlessGeometry geometry = new(Pixel);
        DuelRingPresenter ring = new();
        Vector2 west = new(-32f, 0f);
        Vector2 east = new(32f, 0f);

        ring.Show(Sight(0.4f, west, east));
        ring.Draw(geometry.Batch, 0f, Frame, ImpactFeelOptions.Default, plain: false);

        ring.Glow[SegmentAt(0f)].Should().Be(RingGlow.Calm, "the line starts at the fighter's side");
        ring.Glow[SegmentAt(MathF.PI)].Should().Be(RingGlow.Calm);
        ring.Glow[SegmentAt(MathF.PI / 2f)].Should().Be(RingGlow.Gone);

        ring.Show(Sight(1f, west, east));
        ring.Draw(geometry.Batch, 0f, Frame, ImpactFeelOptions.Default, plain: false);

        ring.Glow.ToArray().Should().AllBeEquivalentTo(RingGlow.Calm);
    }

    [Fact]
    public void Draw_AFighterAtTheEdge_BrightensThatPartOnly_AndPastItBurns()
    {
        using HeadlessGeometry geometry = new(Pixel);
        DuelRingPresenter ring = new();

        ring.Show(Sight(1f, new Vector2(Radius - 40f, 0f), Vector2.Zero));
        ring.Draw(geometry.Batch, 0f, Frame, ImpactFeelOptions.Default, plain: false);
        ring.Glow[SegmentAt(0f)].Should().Be(RingGlow.Near);
        ring.Glow[SegmentAt(MathF.PI)].Should().Be(RingGlow.Calm);

        ring.Show(Sight(1f, new Vector2(Radius + 8f, 0f), Vector2.Zero));
        ring.Draw(geometry.Batch, 0f, Frame, ImpactFeelOptions.Default, plain: false);
        ring.Glow[SegmentAt(0f)].Should().Be(RingGlow.Burning);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dissolve_TheRing_IsGoneAfterItsTime_AndAtOnceWhenTheWorldIsLeft(bool reduceMotion)
    {
        using HeadlessGeometry geometry = new(Pixel);
        DuelRingPresenter ring = new();
        ImpactFeelOptions feel = ImpactFeelOptions.Default with { ReduceMotion = reduceMotion };
        ring.Show(Sight(1f, new Vector2(-32f, 0f), new Vector2(32f, 0f)));

        ring.Dissolve(otherLost: true);
        for (float t = 0f; t < DuelRingPresenter.DissolveSeconds - (2f * Frame); t += Frame)
        {
            ring.Draw(geometry.Batch, t, Frame, feel, plain: false);
            geometry.Clear();
        }

        ring.IsShown.Should().BeTrue();
        ring.Draw(geometry.Batch, 1f, 3f * Frame, feel, plain: false);
        ring.IsShown.Should().BeFalse();
        geometry.VertexCount.Should().Be(0);

        ring.Show(Sight(1f, Vector2.Zero, Vector2.Zero));
        ring.Clear();
        ring.Draw(geometry.Batch, 1f, Frame, feel, plain: false);
        geometry.VertexCount.Should().Be(0);
    }

    [Fact]
    public void Draw_TheRingInASteadyFrame_AllocatesNothing()
    {
        using HeadlessGeometry geometry = new(Pixel);
        DuelRingPresenter ring = new();
        DuelRingSight sight = Sight(1f, new Vector2(Radius, 0f), new Vector2(32f, 0f));

        void One()
        {
            ring.Show(in sight);
            ring.Draw(geometry.Batch, 1f, Frame, ImpactFeelOptions.Default, plain: false);
            geometry.Clear();
        }

        for (int i = 0; i < 60; i++)
        {
            One();
        }

        AllocationWindow window = AllocationProbe.Start();
        for (int i = 0; i < 60; i++)
        {
            One();
        }

        AllocationResult result = window.Stop(60);
        result.Bytes.Should().Be(0L, result.ToString());
    }

    [Fact]
    public void FlagCloth_EachHolder_HasItsOwnSilhouetteInSolidBlack()
    {
        string own = Silhouette(GuildWarFlagOwner.Own);
        string enemy = Silhouette(GuildWarFlagOwner.Enemy);
        string nobody = Silhouette(GuildWarFlagOwner.Neutral);

        own.Should().NotBe(enemy);
        own.Should().NotBe(nobody);
        enemy.Should().NotBe(nobody);
        nobody.Should().NotContain("#", "nobody's flag is a bare pole with a knot");
        own.Should().NotContain(".", "ours is a whole square");
    }

    [Fact]
    public void WarFlags_AChangedHolder_LowersTheOldClothAndRaisesTheNew()
    {
        using HeadlessGeometry geometry = new(Pixel);
        WarFlagPresenter flags = new();
        flags.Show(0, GuildWarFlagOwner.Own, GuildWarFlagOwner.Neutral, GuildWarFlagOwner.Neutral);
        flags.ClothOf(0).Should().Be((GuildWarFlagOwner.Own, 1f), "a flag first seen is already up");

        flags.Show(0, GuildWarFlagOwner.Enemy, GuildWarFlagOwner.Neutral, GuildWarFlagOwner.Neutral);
        flags.Draw(geometry.Batch, 32f, 0f, WarFlagPresenter.ChangeSeconds / 4f, default, ImpactFeelOptions.Default, plain: false);
        flags.ClothOf(0).Should().Be((GuildWarFlagOwner.Own, 0.5f));

        flags.Draw(geometry.Batch, 32f, 0f, WarFlagPresenter.ChangeSeconds, default, ImpactFeelOptions.Default, plain: false);
        flags.ClothOf(0).Should().Be((GuildWarFlagOwner.Enemy, 1f));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void WarFlags_WhereNothingMaySlide_ShowTheNewClothAtOnce(bool plain, bool reduceMotion)
    {
        WarFlagPresenter flags = new();
        flags.Show(0, GuildWarFlagOwner.Own, GuildWarFlagOwner.Neutral, GuildWarFlagOwner.Neutral);
        flags.Show(0, GuildWarFlagOwner.Enemy, GuildWarFlagOwner.Neutral, GuildWarFlagOwner.Neutral);

        flags.ShownCloth(0, ImpactFeelOptions.Default with { ReduceMotion = reduceMotion }, plain)
            .Should().Be((GuildWarFlagOwner.Enemy, 1f));
    }

    [Fact]
    public void EnsureWorldBound_AnotherWorld_TakesRingAndFlagsOffTheGround()
    {
        using GL gl = HeadlessGl.Create();
        using GraphicsDevice device = new(gl);
        using WorldSceneRenderer renderer = new(device, new ViewOptions(), TestMachine.Resources, VectorArtLibrary.LoadOrDefault(TestMachine.Resources));
        renderer.EnsureWorldBound(new StillWorld());
        renderer.DuelRing.Show(Sight(1f, new Vector2(-40f, 0f), new Vector2(40f, 0f)));
        renderer.WarFlags.Show(0, GuildWarFlagOwner.Own, GuildWarFlagOwner.Neutral, GuildWarFlagOwner.Neutral);

        renderer.EnsureWorldBound(new StillWorld());

        renderer.DuelRing.IsShown.Should().BeFalse();
        renderer.WarFlags.Arena.Should().Be(-1);
    }

    private static string Silhouette(GuildWarFlagOwner owner)
    {
        char[] cells = new char[FlagCloth.Length * FlagCloth.Depth];
        Array.Fill(cells, '.');
        for (int column = 0; column < FlagCloth.Length; column++)
        {
            if (!FlagCloth.Rows(owner, column, out int top, out int bottom, out int split))
            {
                continue;
            }

            int half = (FlagCloth.Depth / 2) - split;
            for (int row = top; row < bottom; row++)
            {
                if (split == 0 || row <= half || row >= FlagCloth.Depth - half - 1)
                {
                    cells[(row * FlagCloth.Length) + column] = '#';
                }
            }
        }

        return new string(cells);
    }

    private static DuelRingSight Sight(float drawn, Vector2 own, Vector2 other) => new(Vector2.Zero, Radius, 32f, drawn, own, other);

    private static int SegmentAt(float angle) => (int)(angle / MathF.Tau * GroundRingShape.Segments) % GroundRingShape.Segments;
}
