// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Underground.Motherlode;
using Carbon.Desktop.Ui.Menu;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What every way of mixing two colours gives, byte for byte: a painter must not move by one step.</summary>
public sealed class ColourMixTests
{
    private static readonly ColorRgba s_from = new(200, 40, 10, 90);
    private static readonly ColorRgba s_to = new(15, 230, 101, 220);

    // Red, green and blue after shares 0, 0.3, 0.5 and 1.
    private static readonly (byte R, byte G, byte B)[] s_cut = [(200, 40, 10), (144, 97, 37), (107, 135, 55), (15, 230, 101)];
    private static readonly (byte R, byte G, byte B)[] s_rounded = [(200, 40, 10), (144, 97, 37), (108, 135, 56), (15, 230, 101)];
    private static readonly (byte R, byte G, byte B)[] s_white = [(200, 40, 10), (216, 104, 83), (227, 147, 132), (255, 255, 255)];
    private static readonly float[] s_shares = [0f, 0.3f, 0.5f, 1f];

    [Fact]
    public void MixKeepingAlpha_AtEveryRecordedShare_GivesTheRecordedBytes() =>
        Check(ColorRgba.MixKeepingAlpha, s_cut, [90, 90, 90, 90]);

    [Fact]
    public void MixOpaque_AtEveryRecordedShare_GivesTheRecordedBytes() => Check(ColorRgba.MixOpaque, s_cut, [255, 255, 255, 255]);

    [Fact]
    public void MixAllChannels_AtEveryRecordedShare_GivesTheRecordedBytes() =>
        Check(ColorRgba.MixAllChannels, s_cut, [90, 129, 155, 220]);

    [Fact]
    public void MixRounded_AtEveryRecordedShare_GivesTheRecordedBytes() =>
        Check(MenuPalette.MixRounded, s_rounded, [90, 129, 155, 220]);

    [Fact]
    public void LerpOpaque_TowardWhite_GivesTheRecordedBytes()
    {
        for (int i = 0; i < s_shares.Length; i++)
        {
            (byte r, byte g, byte b) = s_white[i];
            MotherlodePalette.LerpOpaque(s_from, ColorRgba.White, s_shares[i]).Should().Be(new ColorRgba(r, g, b, 255));
        }
    }

    // float.Lerp adds two products and the shared mixes add one to the first colour: the cut to a byte can fall apart.
    [Fact]
    public void LerpOpaque_WhereTheOrderOfFloatsShows_KeepsItsOwnStep()
    {
        ColorRgba from = new(5, 5, 5);

        MotherlodePalette.LerpOpaque(from, ColorRgba.Black, 0.6f).Should().Be(new ColorRgba(1, 1, 1));
        ColorRgba.MixOpaque(from, ColorRgba.Black, 0.6f).Should().Be(new ColorRgba(2, 2, 2));
    }

    [Theory]
    [InlineData(-0.5f, 200, 40, 10)]
    [InlineData(1.5f, 15, 230, 101)]
    public void MixKeepingAlpha_ShareOutsideTheRange_StaysAtTheEnd(float share, int r, int g, int b) =>
        ColorRgba.MixKeepingAlpha(s_from, s_to, share).Should().Be(new ColorRgba((byte)r, (byte)g, (byte)b, 90));

    private static void Check(Func<ColorRgba, ColorRgba, float, ColorRgba> mix, (byte R, byte G, byte B)[] expected, byte[] alpha)
    {
        for (int i = 0; i < s_shares.Length; i++)
        {
            (byte r, byte g, byte b) = expected[i];
            mix(s_from, s_to, s_shares[i]).Should().Be(new ColorRgba(r, g, b, alpha[i]), "that is share {0}", s_shares[i]);
        }
    }
}
