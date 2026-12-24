// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.OpenGL.Device;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>How many copies make a text outline: eight for a thin one, rings for a wide one.</summary>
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
    [InlineData(1f, 9)]
    [InlineData(3f, 25)]
    [InlineData(4f, 49)]
    public void DrawOutlinedString_StampsRings_NoFurtherApartThanOneAndAHalfUnits(float scale, int copies)
    {
        LocaleInfo locale = GameText.Current.Locales.Single(info => info.Code == "en");
        using BitmapFont font = TrueTypeFontLoader.CreateFont(
            TrueTypeFontLoader.RasterizeAtScale("test", GameFontLoader.LoadFaces(locale, GameFontLoader.TryFindFontsDirectory()!), UnicodeGlyphRanges.LatinFull, 1f),
            Substitute.For<ITexture>(),
            1f);

        _sprites.Begin();
        _sprites.DrawOutlinedString(font, "I", Vector2.Zero, ColorRgba.White, ColorRgba.Black, 1, scale);
        int count = (int)typeof(SpriteBatch).GetField("_itemCount", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_sprites)!;
        _sprites.End();

        count.Should().Be(copies, "the face is one of the quads and the outline the rest");
    }
}
