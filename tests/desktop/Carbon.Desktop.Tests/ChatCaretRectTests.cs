// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Chat.Input;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The caret is as tall as the letters also in a font baked for a UI scale, whose glyphs have more texels than units.</summary>
public sealed class ChatCaretRectTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly Texture2D _texture;

    public ChatCaretRectTests() => _texture = new Texture2D(_device.Gl, _device.StateCache, 16, 16);

    public void Dispose()
    {
        _texture.Dispose();
        _device.Dispose();
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(2f)]
    public void CaretRect_ReachesFromTheCapitalToTheDescender_AtAnyBakedScale(float texelsPerUnit)
    {
        BitmapFontAtlas atlas = new(_texture, texelsPerUnit);
        atlas.AddGlyph(new FontGlyph('H', new RectangleF(0f, 0f, 8f * texelsPerUnit, 10f * texelsPerUnit), 0f, 4f, 8f));
        atlas.AddGlyph(new FontGlyph('p', new RectangleF(0f, 0f, 8f * texelsPerUnit, 11f * texelsPerUnit), 0f, 7f, 8f));
        using BitmapFont font = new("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 14f, spaceWidth: 6f));

        RectangleF caret = ChatInputBox.CaretRect(font, x: 30f, y: 100f, pixelScale: texelsPerUnit);

        // Top 100 + 4 x 0.9, foot 100 + (7 + 11) x 0.9, each to the nearest unit.
        caret.Should().Be(new RectangleF(30f, 104f, 1f, 13f));
    }
}
