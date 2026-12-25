// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Fonts.Tests;

/// <summary>Multi-face rasterization and Unicode range baking for Vietnamese text (ADR-023 D5).</summary>
public sealed class TrueTypeFontStackTests
{
    private const string VietnameseSample = "ăâđêôơưĂÂĐÊÔƠƯếỡữặỢ";

    [Fact]
    public void HasGlyph_DisplayAndArcaneLackVietnameseButInterAndRobotoCoverIt()
    {
        byte[] cinzel = ReadFont("cinzel_bold.ttf");
        byte[] uncial = ReadFont("uncial_antiqua.ttf");
        byte[] inter = ReadFont("inter_medium.ttf");
        byte[] roboto = ReadFont("roboto_condensed_bold.ttf");

        HasGlyph(cinzel, 'A').Should().BeTrue();
        HasGlyph(cinzel, 'ế').Should().BeFalse("Cinzel lacks Vietnamese diacritics and falls back to Inter");
        HasGlyph(uncial, 'A').Should().BeTrue();
        HasGlyph(uncial, 'ế').Should().BeFalse("Uncial Antiqua lacks Vietnamese diacritics and falls back to Inter");

        foreach (char ch in VietnameseSample)
        {
            HasGlyph(inter, ch).Should().BeTrue($"Inter must cover '{ch}' (U+{(int)ch:X4})");
            HasGlyph(roboto, ch).Should().BeTrue($"Roboto Condensed must cover '{ch}' (U+{(int)ch:X4})");
        }

        for (int cp = 0x1EA0; cp <= 0x1EF9; cp++)
        {
            HasGlyph(inter, cp).Should().BeTrue($"Inter must cover U+{cp:X4}");
            HasGlyph(roboto, cp).Should().BeTrue($"Roboto Condensed must cover U+{cp:X4}");
        }
    }

    [Fact]
    public void Rasterize_WithFallbackFace_FillsGlyphsThePrimaryFaceLacks()
    {
        FontFaceSource[] faces =
        [
            new("cinzel_bold.ttf", ReadFont("cinzel_bold.ttf"), 16f),
            new("inter_semibold.ttf", ReadFont("inter_semibold.ttf"), 16f),
        ];

        using BitmapFont font = TestFonts.Bake(faces);
        using BitmapFont primaryOnly = TestFonts.Bake([faces[0]], ranges: UnicodeGlyphRanges.Ascii);

        foreach (char ch in VietnameseSample)
        {
            FontGlyph glyph = TestFonts.Glyph(font, ch);
            glyph.Bounds.Width.Should().BeGreaterThan(0f, $"'{ch}' comes from the Inter fallback face");
            glyph.Bounds.Height.Should().BeGreaterThan(0f);
        }

        font.Metrics.LineHeight.Should().Be(primaryOnly.Metrics.LineHeight, "the primary face defines line metrics");
        font.Metrics.BaseLine.Should().Be(primaryOnly.Metrics.BaseLine);
        font.Texture.Width.Should().BeGreaterThanOrEqualTo(512u, "more than 256 glyphs widen the atlas");
    }

    [Fact]
    public void Bake_RangesThatRepeatACodePoint_BakeItOnce()
    {
        FontFaceSource[] faces = [new("inter_medium.ttf", ReadFont("inter_medium.ttf"), 16f)];

        using BitmapFont once = TestFonts.BakeWithPixels(faces, out byte[] expected, ranges: [UnicodeGlyphRanges.PrintableAscii]);
        using BitmapFont twice = TestFonts.BakeWithPixels(
            faces,
            out byte[] pixels,
            ranges: [UnicodeGlyphRanges.PrintableAscii, UnicodeGlyphRanges.PrintableAscii]);

        (twice.Texture.Width, twice.Texture.Height).Should().Be((once.Texture.Width, once.Texture.Height));
        pixels.Should().Equal(expected, "a second copy of a glyph would take room in the atlas");
    }

    [Fact]
    public void Rasterize_VietnameseStack_DrawsDiacriticsAboveTheBaseLetter()
    {
        using BitmapFont font = TestFonts.Bake([new FontFaceSource("inter_medium.ttf", ReadFont("inter_medium.ttf"), 16f)]);

        FontGlyph plain = TestFonts.Glyph(font, 'e');
        FontGlyph toned = TestFonts.Glyph(font, 'ế');

        toned.Bounds.Height.Should().BeGreaterThan(plain.Bounds.Height, "the circumflex and acute add height");
        toned.YOffset.Should().BeLessThan(plain.YOffset, "marks extend above the x-height");
    }

    [Fact]
    public void Rasterize_PreFillsTransparentPixelsWithWhiteRgbToAvoidLinearFilterDarkHalos()
    {
        using BitmapFont font = TestFonts.BakeWithPixels(
            [new FontFaceSource("inter_medium.ttf", ReadFont("inter_medium.ttf"), 16f)],
            out byte[] px,
            ranges: UnicodeGlyphRanges.Ascii);

        px.Length.Should().BeGreaterThan(0);

        bool sawTransparent = false;
        bool sawOpaque = false;
        for (int i = 0; i < px.Length; i += 4)
        {
            px[i].Should().Be(255, "every texel red channel must be 255 for clean linear filtering");
            px[i + 1].Should().Be(255, "every texel green channel must be 255 for clean linear filtering");
            px[i + 2].Should().Be(255, "every texel blue channel must be 255 for clean linear filtering");
            if (px[i + 3] == 0)
            {
                sawTransparent = true;
            }
            else if (px[i + 3] == 255)
            {
                sawOpaque = true;
            }
        }

        sawTransparent.Should().BeTrue();
        sawOpaque.Should().BeTrue();
    }

    [Fact]
    public void Rasterize_ConcaveAndHollowGlyphs_PreservesCountersAndSolidStrokes()
    {
        using BitmapFont font = TestFonts.BakeWithPixels(
            [new FontFaceSource("inter_medium.ttf", ReadFont("inter_medium.ttf"), 32f)],
            out byte[] pixels);
        int atlasWidth = (int)font.Texture.Width;

        // 'O', '8', and Vietnamese glyphs 'Ệ', 'Đ' have counters and stacked curves that exercise non-zero winding.
        foreach (char ch in new[] { 'O', '8', 'Ệ', 'Đ' })
        {
            FontGlyph info = TestFonts.Glyph(font, ch);
            int gx = (int)info.Bounds.X;
            int gy = (int)info.Bounds.Y;
            int gw = (int)info.Bounds.Width;
            int gh = (int)info.Bounds.Height;
            gw.Should().BeGreaterThan(4);
            gh.Should().BeGreaterThan(4);

            int opaque = 0;
            int transparent = 0;
            for (int py = 0; py < gh; py++)
            {
                for (int px = 0; px < gw; px++)
                {
                    byte a = pixels[((((gy + py) * atlasWidth) + gx + px) * 4) + 3];
                    if (a == 255)
                    {
                        opaque++;
                    }
                    else if (a == 0)
                    {
                        transparent++;
                    }
                }
            }

            opaque.Should().BeGreaterThan(0, $"glyph '{ch}' must have solid strokes");
            transparent.Should().BeGreaterThan(0, $"glyph '{ch}' must preserve hollow counters / outer corners");
        }

        // Specifically verify the center of 'O' is hollow (alpha == 0).
        FontGlyph o = TestFonts.Glyph(font, 'O');
        int centerX = (int)o.Bounds.X + ((int)o.Bounds.Width / 2);
        int centerY = (int)o.Bounds.Y + ((int)o.Bounds.Height / 2);
        byte centerAlpha = pixels[(((centerY * atlasWidth) + centerX) * 4) + 3];
        centerAlpha.Should().Be(0, "the interior counter of 'O' must remain empty");
    }

    private static bool HasGlyph(byte[] font, int codePoint) => TrueTypeFontLoader.HasGlyph(font, codePoint);

    private static byte[] ReadFont(string fileName) => TestFonts.Read(fileName);
}
