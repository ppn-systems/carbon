// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Ui.Fonts;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>An outlined letter is its baked edge and its face (ADR-146), however large it is drawn.</summary>
public sealed class TextOutlineTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;

    public TextOutlineTests() => _sprites = new SpriteBatch(_device);

    public void Dispose()
    {
        _sprites.Dispose();
        _device.Dispose();
    }

    [Theory]
    [InlineData(0.75f)]
    [InlineData(0.875f)]
    [InlineData(1f)]
    [InlineData(1.25f)]
    [InlineData(1.5f)]
    [InlineData(2f)]
    public void An_outlined_letter_is_two_quads(float uiScale)
    {
        LocaleInfo locale = GameText.Current.Locales.Single(info => info.Code == "en");
        using BitmapFont font = TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory(TestMachine.Resources)!).Faces(locale), uiScale);

        foreach (float scale in new[] { 0.75f, 1f, 1.3f, 1.8f, 3f, 4f })
        {
            _sprites.Begin();
            _sprites.DrawOutlinedString(font, "I", Vector2.Zero, ColorRgba.White, ColorRgba.Black, scale);
            int count = BatchContents.SpriteCount(_sprites);
            _sprites.End();

            count.Should().Be(2, $"one quad is the edge and one the face, at text scale {scale}");
        }
    }
}
