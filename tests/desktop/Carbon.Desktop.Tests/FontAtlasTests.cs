// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Ui.Fonts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What holds for every font the game bakes, in each language, and for the one carried in the program.</summary>
public sealed class FontAtlasTests : IDisposable
{
    private readonly GraphicsDevice _device = new(HeadlessGl.Create());

    public void Dispose() => _device.Dispose();

    public static TheoryData<float> Scales() => new() { 0.75f, 0.875f, 1f, 1.25f, 1.5f, 2f };

    [Theory]
    [MemberData(nameof(Scales))]
    public void Every_letter_with_a_face_has_an_edge(float scale) => this.ForEveryFont(scale, static (font, glyphs) =>
    {
        foreach (FontGlyph glyph in glyphs.Where(static glyph => glyph.Bounds.Width > 0f))
        {
            float wider = glyph.Edge.Width - glyph.Bounds.Width;
            wider.Should().BeGreaterThanOrEqualTo(4f, $"U+{glyph.Character:X4} of {font.Name}");
            (glyph.Edge.Height - glyph.Bounds.Height).Should().Be(wider, "the edge is as wide on every side");
        }
    });

    [Theory]
    [MemberData(nameof(Scales))]
    public void No_cell_touches_another(float scale) => this.ForEveryFont(scale, static (font, glyphs) =>
    {
        int width = (int)font.Texture.Width;
        int height = (int)font.Texture.Height;
        bool[] taken = new bool[width * height];
        List<string> touching = [];
        foreach ((int code, RectangleF cell) in glyphs.SelectMany(static glyph => new[] { (glyph.Character, glyph.Bounds), (glyph.Character, glyph.Edge) }))
        {
            if (cell.Width <= 0f)
            {
                continue;
            }

            int left = (int)cell.X;
            int top = (int)cell.Y;
            int right = left + (int)cell.Width;
            int bottom = top + (int)cell.Height;
            (left >= 1 && top >= 1 && right < width && bottom < height).Should().BeTrue($"U+{code:X4} of {font.Name} lies inside its atlas");

            // A texel of room on every side is nobody else's.
            for (int y = top - 1; y <= bottom; y++)
            {
                for (int x = left - 1; x <= right; x++)
                {
                    if (taken[(y * width) + x])
                    {
                        touching.Add($"U+{code:X4} of {font.Name} at {x},{y}");
                    }
                }
            }

            for (int y = top; y < bottom; y++)
            {
                taken.AsSpan((y * width) + left, right - left).Fill(true);
            }
        }

        touching.Should().BeEmpty();
    });

    [Theory]
    [MemberData(nameof(Scales))]
    public void An_atlas_fits_a_texture_of_4096(float scale) => this.ForEveryFont(scale, static (font, _) =>
    {
        font.Texture.Width.Should().BeLessThanOrEqualTo(4096u, font.Name);
        font.Texture.Height.Should().BeLessThanOrEqualTo(4096u, font.Name);
    });

    private void ForEveryFont(float scale, Action<BitmapFont, IReadOnlyList<FontGlyph>> check)
    {
        foreach (LocaleInfo locale in GameText.Current.Locales)
        {
            using GameFontSet set = GameFontLoader.LoadFontSet(_device, TestMachine.Resources, locale, scale);
            BitmapFont[] fonts = [set.Ui, set.Display, set.Arcane, set.Numeric, set.Wordmark, set.Caption, set.NumericCaption];
            foreach (BitmapFont font in fonts.Distinct())
            {
                Check(font, check);
            }
        }

        using BitmapFont embedded = EmbeddedPixelFont.Create(_device);
        Check(embedded, check);
    }

    private static void Check(BitmapFont font, Action<BitmapFont, IReadOnlyList<FontGlyph>> check)
    {
        List<FontGlyph> glyphs = [];
        for (int code = 1; code <= char.MaxValue; code++)
        {
            if (TestFonts.TryGetOwnGlyph(font, code, out FontGlyph glyph))
            {
                glyphs.Add(glyph);
            }
        }

        glyphs.Count.Should().BeGreaterThan(90, font.Name);
        check(font, glyphs);
    }
}
