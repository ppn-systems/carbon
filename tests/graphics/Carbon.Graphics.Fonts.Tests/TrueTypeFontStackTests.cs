// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using Carbon.Graphics.Fonts.TrueType;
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

        TrueTypeRasterizedFont font = TrueTypeFontLoader.Rasterize("display", faces, UnicodeGlyphRanges.LatinFull);
        TrueTypeRasterizedFont primaryOnly = TrueTypeFontLoader.RasterizeAscii("CinzelBold", faces[0].Data, 16f);

        foreach (char ch in VietnameseSample)
        {
            RasterizedGlyphInfo glyph = font.Glyphs.Should().ContainSingle(g => g.CodePoint == ch, $"'{ch}' comes from the Inter fallback face").Which;
            glyph.Bounds.Width.Should().BeGreaterThan(0f);
            glyph.Bounds.Height.Should().BeGreaterThan(0f);
        }

        font.Metrics.LineHeight.Should().Be(primaryOnly.Metrics.LineHeight, "the primary face defines line metrics");
        font.Metrics.BaseLine.Should().Be(primaryOnly.Metrics.BaseLine);
        font.AtlasWidth.Should().BeGreaterThanOrEqualTo(512u, "more than 256 glyphs widen the atlas");
        font.Glyphs.Select(g => g.CodePoint).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Rasterize_VietnameseStack_DrawsDiacriticsAboveTheBaseLetter()
    {
        TrueTypeRasterizedFont font = TrueTypeFontLoader.Rasterize(
            "vi",
            [new FontFaceSource("inter_medium.ttf", ReadFont("inter_medium.ttf"), 16f)],
            UnicodeGlyphRanges.LatinFull);

        RasterizedGlyphInfo plain = font.Glyphs.Single(g => g.CodePoint == 'e');
        RasterizedGlyphInfo toned = font.Glyphs.Single(g => g.CodePoint == 'ế');

        toned.Bounds.Height.Should().BeGreaterThan(plain.Bounds.Height, "the circumflex and acute add height");
        toned.YOffset.Should().BeLessThan(plain.YOffset, "marks extend above the x-height");
    }

    [Fact]
    public void Rasterize_PreFillsTransparentPixelsWithWhiteRgbToAvoidLinearFilterDarkHalos()
    {
        TrueTypeRasterizedFont font = TrueTypeFontLoader.Rasterize(
            "ui",
            [new FontFaceSource("inter_medium.ttf", ReadFont("inter_medium.ttf"), 16f)],
            UnicodeGlyphRanges.Ascii);

        byte[] px = font.RgbaPixels;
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
        TrueTypeRasterizedFont font = TrueTypeFontLoader.Rasterize(
            "counters",
            [new FontFaceSource("inter_medium.ttf", ReadFont("inter_medium.ttf"), 32f)],
            UnicodeGlyphRanges.LatinFull);

        // 'O', '8', and Vietnamese glyphs 'Ệ', 'Đ' have counters and stacked curves that exercise non-zero winding.
        foreach (char ch in new[] { 'O', '8', 'Ệ', 'Đ' })
        {
            RasterizedGlyphInfo info = font.Glyphs.Single(g => g.CodePoint == ch);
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
                    byte a = font.RgbaPixels[((((gy + py) * (int)font.AtlasWidth) + gx + px) * 4) + 3];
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
        RasterizedGlyphInfo o = font.Glyphs.Single(g => g.CodePoint == 'O');
        int centerX = (int)o.Bounds.X + ((int)o.Bounds.Width / 2);
        int centerY = (int)o.Bounds.Y + ((int)o.Bounds.Height / 2);
        byte centerAlpha = font.RgbaPixels[(((centerY * (int)font.AtlasWidth) + centerX) * 4) + 3];
        centerAlpha.Should().Be(0, "the interior counter of 'O' must remain empty");
    }

    private static bool HasGlyph(byte[] font, int codePoint) => TrueTypeFontLoader.HasGlyph(font, codePoint);

    private static byte[] ReadFont(string fileName)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "resources", "fonts")))
        {
            dir = dir.Parent;
        }

        dir.Should().NotBeNull("test must locate repository resources/fonts directory");
        return File.ReadAllBytes(Path.Combine(dir.FullName, "resources", "fonts", fileName));
    }
}
