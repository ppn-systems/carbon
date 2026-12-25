// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Fonts.TrueType;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Fonts.Tests;

/// <summary>
/// Every glyph of every shipped font, to the byte: size, offsets, advance and coverage. A change to these values changes
/// how the game's text looks; make one only on purpose.
/// </summary>
public sealed class GlyphHashTests
{
    [Theory]
    [MemberData(nameof(Fonts))]
    public void Bake_ShippedFont_DrawsEveryGlyphAsRecorded(string file, float pixelSize, string expected)
    {
        using BitmapFont font = TestFonts.BakeWithPixels([new FontFaceSource(file, TestFonts.Read(file), pixelSize)], out byte[] pixels);

        Hash(font, pixels).Should().Be(expected);
    }

    public static TheoryData<string, float, string> Fonts() => new()
    {
        { "roboto_condensed_bold.ttf", 12f, "125e6fb0a22fd95439e2cac032f846912188663260beb6899a7b1d78f571de39" },
        { "roboto_condensed_bold.ttf", 16f, "73247d0d3111b1fab3614d24baa4e3c0e36e51d6abe415aa2c95d9b73c266412" },
        { "roboto_condensed_bold.ttf", 32f, "62ce73eb64f61137169b1f0d075b5c8886ce1616ad8377cdc0ac295bd98d4861" },
        { "playfair_display_sc_bold.ttf", 12f, "a433abe6e57868937db21f0233b6075453887ab9b69008bf045f79a8e0780dc9" },
        { "playfair_display_sc_bold.ttf", 16f, "e5d738d0a80b7f6ac31912f5cc62e8159f767094ebf8e587e9442596ddaba8aa" },
        { "playfair_display_sc_bold.ttf", 32f, "ee45d4ce749c91b872b3e87c129ddec608c6ecdd9af38428622b3829e4ae0e79" },
        { "inter_medium.ttf", 12f, "220f4c6c6d4bc466cd181f758901dbdd1abe800b0592653edffd7c91340c30c5" },
        { "inter_medium.ttf", 16f, "afe2481137a276f7a2fd9102f3d1479000c913747095633af8e533c113c08d23" },
        { "inter_medium.ttf", 32f, "f383ecfe9d6d3c54b1709ac9ce4d504d56ce8ec43ff0e99a9ffe168194ac226e" },
        { "inter_semibold.ttf", 12f, "9cb887013960fa9e5d9732f74608d5067c56e5fc92c81b29365101ed58e7fe31" },
        { "inter_semibold.ttf", 16f, "e342235b5d51f3a0619b9c0356be703d5b10688f8eeb5462edfd7937deb384b0" },
        { "inter_semibold.ttf", 32f, "f9920520b5ef0188926f0769c129f57ac28603a261476e40b810994ae87cfce0" },
        { "uncial_antiqua.ttf", 12f, "f90f9e0920bb069aa97c46f1bfaf3222378e1f0c8bc42802dbfe82882ede3e0e" },
        { "uncial_antiqua.ttf", 16f, "b410c69340b678bdcaf94e0a4086d5b29339e2d63ac287a37534112515df4f67" },
        { "uncial_antiqua.ttf", 32f, "ef9aeec48e4120e067a51ece72d79a7ae7343861d6c7bdf28a789f97d84747a2" },
        { "cinzel_bold.ttf", 12f, "9d90ef9c5e00cfae7cc2b0cb7a13f1a44fc4fe697eee13ddd399f90c1c8a0471" },
        { "cinzel_bold.ttf", 16f, "d5c88490ff33042342b570a72d7b088bd235e245d0206aeb1df33f9f62f35669" },
        { "cinzel_bold.ttf", 32f, "8850c04e8441b1ed3946974c2cb222c75ffd182e23ac78ea5da92b80f1b13a09" },
    };

    private static string Hash(BitmapFont font, byte[] pixels)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        FontMetrics metrics = font.Metrics;
        Append(hash, $"{metrics.FontSize}|{metrics.LineHeight}|{metrics.BaseLine}|{metrics.SpaceWidth}|{metrics.TabWidth}");
        int atlasWidth = (int)font.Texture.Width;
        foreach (CodePointRange range in UnicodeGlyphRanges.LatinFull)
        {
            for (int codePoint = range.First; codePoint <= range.Last; codePoint++)
            {
                if (!TestFonts.TryGetOwnGlyph(font, codePoint, out FontGlyph glyph))
                {
                    continue;
                }

                int width = (int)glyph.Bounds.Width;
                int height = (int)glyph.Bounds.Height;
                Append(hash, $"{codePoint}|{width}|{height}|{glyph.XOffset}|{glyph.YOffset}|{glyph.XAdvance}");
                for (int y = 0; y < height; y++)
                {
                    int row = (((int)glyph.Bounds.Y + y) * atlasWidth) + (int)glyph.Bounds.X;
                    for (int x = 0; x < width; x++)
                    {
                        hash.AppendData(pixels, ((row + x) * 4) + 3, 1);
                    }
                }
            }
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static void Append(IncrementalHash hash, FormattableString line) =>
        hash.AppendData(Encoding.UTF8.GetBytes(line.ToString(CultureInfo.InvariantCulture)));
}
