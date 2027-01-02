// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.Desktop.Tests.Fakes;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.ItemCells.Cards;
using Carbon.App.Hud.Reveal;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Session;
using Carbon.App.Ui.Fonts;
using Carbon.App.Ui.Skin;
using Carbon.App.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The reveal draws a frame without allocating, while it shakes, rolls and rests.</summary>
[Collection("GameText")]
public sealed class RevealAllocationTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly Texture2D _atlasTexture;
    private readonly BitmapFont _font;
    private readonly GameFontSet _fonts;
    private readonly IVectorArtLibrary? _art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources);
    private readonly MultiplayerSession _world = new(new ServerOptions(), TestMachine.Paths());

    public RevealAllocationTests()
    {
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device, TestMachine.Resources);
        _atlasTexture = new Texture2D(_device.Gl, _device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(_atlasTexture);
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        _font = new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        _fonts = new GameFontSet(_font);
        _world.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items"));
    }

    public void Dispose()
    {
        _fonts.Dispose();
        _font.Dispose();
        _atlasTexture.Dispose();
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
        _world.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData(0.7f)]
    [InlineData(1.3f)]
    [InlineData(2.05f)]
    [InlineData(3.6f)]
    [InlineData(6f)]
    public void Frame_AtOneMoment_AllocatesNothing(float at)
    {
        HudReveal reveal = new(static _ => "Thing", static id => (byte)(id % 5), static () => false, new ItemCardFactory(_world, _world).Card());
        reveal.Open(1, "Source", [new RevealPrize(2, 1), new RevealPrize(3, 12), new RevealPrize(4, 2)], [5, 6, 7]);
        reveal.Show.Step(at, Vector2.Zero);
        WindowFrame frame = new(
            _art, _sprites, _geometry, _skin, _fonts, Matrix4x4.Identity, Matrix4x4.Identity, 1280, 720, null, AnimTime: at, TransitionAlpha: 1f);

        AllocationResult result = AllocationProbe.Measure(120, 120, _ => reveal.Draw(in frame));

        result.Bytes.Should().Be(0, result.ToString());
    }
}
