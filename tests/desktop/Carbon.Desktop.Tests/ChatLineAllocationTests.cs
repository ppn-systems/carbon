// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The open chat line draws a frame nothing changed in without allocating.</summary>
public sealed class ChatLineAllocationTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;
    private readonly GeometryBatch _geometry;
    private readonly NineSliceUiSkin _skin;
    private readonly Texture2D _atlasTexture;
    private readonly BitmapFont _font;
    private readonly IChatSession _session = Substitute.For<IChatSession>();

    public ChatLineAllocationTests()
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
    }

    public void Dispose()
    {
        _font.Dispose();
        _atlasTexture.Dispose();
        _skin.Dispose();
        _geometry.Dispose();
        _sprites.Dispose();
        _device.Dispose();
    }

    [Theory]
    [InlineData("short")]
    [InlineData("a line that is much longer than the box, so only the part that holds the caret is drawn of it")]
    public void Frame_WithTheLineOpenAndUnchanged_AllocatesNothing(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        ChatPanelState state = new();
        ChatPanelWidget widget = new(state);
        state.RestoreInput(line);
        for (int i = 0; i < line.Length / 2; i++)
        {
            _ = state.InputLine.Press(new EditingKeyPress(EditingKey.Left));
        }

        _session.AvailableCommands.Returns([]);
        widget.Update(_session, 0.016f, mouse: null, Width, Height, world: null, social: null);

        AllocationResult result = AllocationProbe.Measure(120, 120, _ =>
        {
            state.Step(0.016f, hovered: false);
            _sprites.Begin();
            widget.DrawSkin(_sprites, _skin, _font, Width, Height);
            _sprites.End();
            _geometry.Begin(Matrix4x4.Identity);
            widget.DrawGeometry(_geometry, art: null, Width, Height);
            _geometry.End();
            _sprites.Begin();
            widget.DrawText(_sprites, _font, _font, Width, Height, diamonds: 0);
            _sprites.End();
        });

        result.Bytes.Should().Be(0L, result.ToString());
    }
}
