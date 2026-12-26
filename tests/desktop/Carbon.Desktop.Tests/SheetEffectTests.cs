// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Tests.Fakes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Graphics.Assets.Decoders;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Sheet effects on the art-pixel grid and the badges above a head.</summary>
public sealed class SheetEffectTests : IDisposable
{
    private static readonly Vector2 s_hero = new(100.4f, 200.2f);

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteVfxLibrary _library;
    private readonly SpriteVfxLayer _layer = new() { Presentation = new VfxPresentation(ReduceFlashes: false, ArtPixel: 1.5f) };

    public SheetEffectTests() => _library = SpriteVfxLibrary.Load(_device);

    public void Dispose()
    {
        _library.Dispose();
        _device.Dispose();
    }

    private void Play(float seconds, params WorldVfxEvent[] events)
    {
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.RemoteEntities.Returns([]);
        world.LocalPlayerInterpolatedPosition.Returns(s_hero);
        world.Events.When(w => w.DrainVfxEvents(Arg.Any<List<WorldVfxEvent>>())).Do(call => call.Arg<List<WorldVfxEvent>>().AddRange(events));
        _layer.Update(world, _library, seconds);
    }

    private List<SpriteVfxLayer.SheetDraw> Drawn()
    {
        List<SpriteVfxLayer.SheetDraw> drawn = [];
        for (int i = 0; i < _layer.ActiveCount; i++)
        {
            if (_layer.TryDescribe(i, _library, out SpriteVfxLayer.SheetDraw draw))
            {
                drawn.Add(draw);
            }
        }

        return drawn;
    }

    private static WorldVfxEvent Badge(VfxClipId clip) => new(clip, s_hero, FollowLocalPlayer: true);

    [Theory]
    [InlineData(1.5f)]
    [InlineData(0.75f)]
    [InlineData(2.2f)]
    public void EverySheet_IsDrawnAtAWholeNumberOfArtPixels(float artPixel)
    {
        List<ResolvedVfxClip> clips = VfxManifestMerger.Merge(VfxManifest.LoadOrNull(out string? directory), directory, null);
        clips.Should().NotBeEmpty();

        foreach (ResolvedVfxClip clip in clips)
        {
            _library.TryGet((VfxClipId)clip.Id, pixelArt: true, out SpriteVfxLibrary.LoadedClip loaded).Should().BeTrue();
            foreach (float eventScale in (float[])[0.15f, 0.78f, 1.05f, 1.3f, 1.43f])
            {
                float pixels = SpriteVfxLayer.DrawScale(eventScale * clip.DefaultScale, loaded.Shrink, artPixel) / artPixel;

                pixels.Should().BeGreaterThanOrEqualTo(1f);
                pixels.Should().BeApproximately(MathF.Round(pixels), 1e-4f, $"clip {clip.Id} at {eventScale}");
            }
        }
    }

    [Fact]
    public void LargeSheets_AreHalvedOnce_BadgesTwice_AndSmallOnesKept()
    {
        _library.TryGet(VfxClipId.ImpactBlueLarge, pixelArt: true, out SpriteVfxLibrary.LoadedClip large).Should().BeTrue();
        _library.TryGet(VfxClipId.ImpactBlueSmall, pixelArt: true, out SpriteVfxLibrary.LoadedClip small).Should().BeTrue();
        _library.TryGet(VfxClipId.SpellDefenseLarge, pixelArt: true, out SpriteVfxLibrary.LoadedClip badge).Should().BeTrue();
        _library.TryGet(VfxClipId.ImpactBlueLarge, out SpriteVfxLibrary.LoadedClip full).Should().BeTrue();

        (large.Shrink, small.Shrink, badge.Shrink, full.Shrink).Should().Be((2f, 1f, 4f, 1f));
        large.Frames[0].Width.Should().Be(full.Frames[0].Width / 2f);
        badge.Frames[0].Width.Should().Be(32f);
    }

    [Fact]
    public void Halved_TakesTheMostFrequentColourOfEachBlock()
    {
        byte[] red = [255, 0, 0, 255];
        byte[] blue = [0, 0, 255, 255];
        byte[] none = [0, 0, 0, 0];

        // Block 1: two red, one blue, one clear. Block 2: two clear, two blue (the tie goes to the opaque).
        byte[] pixels = [.. red, .. blue, .. none, .. none, .. none, .. red, .. blue, .. blue];
        (DecodedImage sheet, RectangleF[] frames) = SpriteVfxLibrary.Halved(new DecodedImage(4, 2, pixels), [new RectangleF(0, 0, 4, 2)], 1);

        frames[0].Width.Should().Be(2f);
        sheet.Pixels.ToArray().Should().Equal([.. red, .. blue]);
    }

    [Theory]
    [InlineData(100, 100)]
    [InlineData(40, 40)]
    public void Halved_SheetSmallerThanItsFrameGrid_LeavesTheRestEmpty(int width, int height)
    {
        byte[] pixels = new byte[width * height * 4];
        pixels.AsSpan().Fill(255);
        RectangleF[] grid = [new(0, 0, 96, 96), new(96, 0, 96, 96), new(0, 96, 96, 96), new(96, 96, 96, 96)];

        (DecodedImage sheet, RectangleF[] frames) = SpriteVfxLibrary.Halved(new DecodedImage(width, height, pixels), grid, 1);

        frames.Should().HaveCount(4);
        frames[0].Width.Should().Be((Math.Min(width, 96) + 1) / 2);
        frames[3].Width.Should().Be((Math.Max(0, width - 96) + 1) / 2);
        sheet.Width.Should().BePositive();
    }

    [Fact]
    public void Sheets_StandOnWholePixelsAndTurnInQuarters()
    {
        this.Play(0.01f, new WorldVfxEvent(VfxClipId.WarpDashLarge, s_hero, Rotation: 0.5f));

        SpriteVfxLayer.SheetDraw draw = this.Drawn().Single();

        draw.Position.Should().Be(new Vector2(100.5f, 199.5f));
        draw.Rotation.Should().BeOneOf(0f, MathF.PI / 2f);
        (draw.Rotation % (MathF.PI / 2f)).Should().Be(0f);
    }

    [Fact]
    public void WithoutPixelArt_SheetsAreDrawnAsAsked()
    {
        _layer.Presentation = new VfxPresentation(ReduceFlashes: false, ArtPixel: 0f);
        this.Play(0.01f, new WorldVfxEvent(VfxClipId.ImpactBlueLarge, s_hero, Scale: 1.3f));

        SpriteVfxLayer.SheetDraw draw = this.Drawn().Single();

        draw.Position.Should().Be(s_hero);
        draw.Scale.Should().BeApproximately(1.3f, 1e-5f);
    }

    [Fact]
    public void ReduceFlashes_SoftensAdditiveSheetsOnly()
    {
        _layer.Presentation = new VfxPresentation(ReduceFlashes: true, ArtPixel: 1.5f);
        this.Play(0.01f, new WorldVfxEvent(VfxClipId.ImpactBlueSmall, s_hero, Additive: true));
        byte additive = this.Drawn().Single().Alpha;
        this.Play(1f);
        this.Play(0.01f, new WorldVfxEvent(VfxClipId.ImpactBlueSmall, s_hero, Additive: false));

        additive.Should().Be(114, "45 percent of full");
        this.Drawn().Single().Alpha.Should().Be(255);
    }

    [Fact]
    public void Badges_AppearAboveTheHead_OneAfterAnother_SideBySide()
    {
        this.Play(0.01f, Badge(VfxClipId.SpellDefenseLarge), Badge(VfxClipId.SpellAttackLarge), Badge(VfxClipId.SpellHasteLarge));
        this.Drawn().Should().HaveCount(1);

        this.Play(0.16f);
        this.Drawn().Should().HaveCount(2);

        this.Play(0.16f);
        List<SpriteVfxLayer.SheetDraw> three = this.Drawn();

        three.Should().HaveCount(3);
        three.Should().OnlyContain(d => d.Position.Y == 144f, "56 units above the figure, on a whole art pixel");
        three.Select(d => d.Position.X).Order().Should().Equal(70.5f, 100.5f, 130.5f);
        three.Should().OnlyContain(d => d.Scale == 1.5f, "one art pixel for each pixel of the quartered sheet");
    }

    [Fact]
    public void Badge_HoldsThenFadesThenLeaves()
    {
        this.Play(0.01f, Badge(VfxClipId.SpellDefenseLarge));
        this.Play(0.4f);
        this.Drawn().Single().Alpha.Should().Be(255);

        this.Play(0.14f);
        this.Drawn().Single().Alpha.Should().BeInRange(1, 200);

        this.Play(0.12f);
        _layer.ActiveCount.Should().Be(0);
    }
}
