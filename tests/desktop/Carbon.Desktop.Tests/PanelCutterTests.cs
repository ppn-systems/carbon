// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Assets.Decoders;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// A panel picture cut into body and frame, on small drawn pictures: <c>F</c> and <c>C</c> are opaque art, <c>h</c> is art
/// at half alpha and <c>.</c> is clear. In the cut pictures <c>#</c> is a white body pixel.
/// </summary>
public sealed class PanelCutterTests
{
    [Fact]
    public void Cut_OpaqueCentre_IsTheBodyAndTheUnreachedArtIsTheFrame() => Check(
        [
            ".........",
            ".FFFFFFF.",
            ".F.....F.",
            ".F.CCC.F.",
            ".F.....F.",
            ".FFFFFFF.",
            ".........",
        ],
        [
            ".........",
            ".........",
            "..#####..",
            "..#####..",
            "..#####..",
            ".........",
            ".........",
        ],
        [
            ".........",
            ".FFFFFFF.",
            ".F.....F.",
            ".F.....F.",
            ".F.....F.",
            ".FFFFFFF.",
            ".........",
        ]);

    [Fact]
    public void Cut_ClearCentre_FillsWhatTheArtEncloses() => Check(
        [
            ".......",
            ".FFFFF.",
            ".F...F.",
            ".F...F.",
            ".F...F.",
            ".FFFFF.",
            ".......",
        ],
        [
            ".......",
            ".......",
            "..###..",
            "..###..",
            "..###..",
            ".......",
            ".......",
        ],
        [
            ".......",
            ".FFFFF.",
            ".F...F.",
            ".F...F.",
            ".F...F.",
            ".FFFFF.",
            ".......",
        ]);

    [Fact]
    public void Cut_ClearMoatInsideTheFrame_StaysFilledAroundTheCentre() => Check(
        [
            "FFFFF",
            "F...F",
            "F.C.F",
            "F.h.F",
            "FFFFF",
        ],
        [
            ".....",
            ".###.",
            ".###.",
            ".#.#.",
            ".....",
        ],
        [
            "FFFFF",
            "F...F",
            "F...F",
            "F.h.F",
            "FFFFF",
        ]);

    [Theory]
    [InlineData(95, 200, 95, 200, 1)]
    [InlineData(200, 95, 200, 95, 1)]
    [InlineData(96, 96, 48, 48, 2)]
    [InlineData(98, 100, 49, 50, 2)]
    public void Cut_KeepsEverySecondPixel_OnlyFrom96(int width, int height, int cutWidth, int cutHeight, int step)
    {
        // Half alpha everywhere: no body, so the frame shows which pixels were taken.
        byte[] pixels = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                new byte[] { (byte)x, (byte)y, 7, 128 }.CopyTo(pixels, ((y * width) + x) * 4);
            }
        }

        PanelImage cut = PanelCutter.Cut(new DecodedImage(width, height, pixels));

        (cut.Width, cut.Height).Should().Be((cutWidth, cutHeight));
        cut.Body.Should().OnlyContain(b => b == 0).And.HaveCount(cutWidth * cutHeight * 4);
        for (int y = 0; y < cutHeight; y++)
        {
            for (int x = 0; x < cutWidth; x++)
            {
                cut.Frame.AsSpan(((y * cutWidth) + x) * 4, 4).ToArray().Should().Equal((byte)(x * step), (byte)(y * step), 7, 128);
            }
        }
    }

    private static void Check(string[] picture, string[] body, string[] frame)
    {
        PanelImage cut = PanelCutter.Cut(new DecodedImage(picture[0].Length, picture.Length, Pixels(picture)));

        (cut.Width, cut.Height).Should().Be((picture[0].Length, picture.Length));
        cut.Body.Should().Equal(Pixels(body));
        cut.Frame.Should().Equal(Pixels(frame));
    }

    private static byte[] Pixels(string[] rows)
    {
        int width = rows[0].Length;
        byte[] pixels = new byte[width * rows.Length * 4];
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < width; x++)
            {
                byte[] pixel = rows[y][x] switch
                {
                    'F' => [200, 150, 100, 255],
                    'C' => [30, 40, 50, 255],
                    'h' => [60, 70, 80, 128],
                    '#' => [255, 255, 255, 255],
                    '.' => [0, 0, 0, 0],
                    _ => throw new ArgumentOutOfRangeException(nameof(rows)),
                };
                pixel.CopyTo(pixels, ((y * width) + x) * 4);
            }
        }

        return pixels;
    }
}
