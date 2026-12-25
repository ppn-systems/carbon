// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The thumb of the quest book's scroll bar is dragged and let go; the book takes only clicks.</summary>
[Collection("GameText")]
public sealed class QuestBookScrollBarTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly Texture2D _atlasTexture;
    private readonly BitmapFont _font;
    private readonly GameFontSet _fonts;
    private readonly MultiplayerSession _world = new(new DesktopOptions());
    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;

    public QuestBookScrollBarTests()
    {
        _sprites = new SpriteBatch(_device);
        _geometry = new GeometryBatch(_device);
        _skin = NineSliceUiSkin.Load(_device);
        _atlasTexture = new Texture2D(_device.Gl, _device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(_atlasTexture);
        for (char c = ' '; c <= '~'; c++)
        {
            atlas.AddGlyph(new FontGlyph(c, new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        }

        _font = new BitmapFont("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));
        _fonts = new GameFontSet(_font);
        _world.Feature<GameConfigSession>().Apply(ShippedConfig.Catalog("items", "food", "recipes", "monsters", "progression", "quests"));
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state, uiSettings: new UiSettings());
    }

    public void Dispose()
    {
        _hud.Dispose();
        _fonts.Dispose();
        _font.Dispose();
        _atlasTexture.Dispose();
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
        _world.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void Thumb_FollowsTheHeldPointerAndIsLetGoWithTheButton()
    {
        using QuestStatus status = new() { Completed = (ushort)_world.Quests.Catalog.Count };
        QuestSession quests = (QuestSession)typeof(MultiplayerSession)
            .GetField("_quests", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(_world)!;
        quests.OnStatus(status);
        QuestWindow window = _hud.QuestWindow;
        this.Render(window, default);
        _ = window.HandleWheel(this.Pointer(default), 0);
        RectangleF panel = QuestWindowLayout.Panel(Width, Height);
        RectangleF track = QuestWindowLayout.ScrollTrack(in panel);
        RectangleF thumb = UiScrollBar.ThumbRect(in track, window.Log.Range);
        Vector2 grab = thumb.Center;

        _state.PointerDown = true;
        _ = window.HandlePointer(this.Pointer(grab));
        this.Render(window, new Vector2(grab.X, track.Y));

        window.Log.Range.First.Should().Be(0, "the thumb was dragged to the top of its track");
        window.Log.ScrollBar.IsDragging.Should().BeTrue();

        _state.PointerDown = false;
        this.Render(window, new Vector2(grab.X, track.Bottom));

        window.Log.ScrollBar.IsDragging.Should().BeFalse();
        window.Log.Range.First.Should().Be(0, "a pointer that is let go moves nothing");
    }

    private HudPointer Pointer(Vector2 mouse) =>
        new(_world, Substitute.For<IGameplayController>(), Substitute.For<ITraderSession>(), Substitute.For<ISocialSession>(), mouse, Width, Height);

    private void Render(QuestWindow window, Vector2 mouse) =>
        window.Render(new HudWindowFrame(_world, null, _sprites, _geometry, _skin, _fonts, Matrix4x4.Identity, Matrix4x4.Identity, Width, Height, mouse, 0f, 1f));
}
