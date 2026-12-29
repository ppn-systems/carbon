// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>The colour of each ink, and the letter a drawing writes it with.</summary>
internal static class CropPalette
{
    // In the order of CropInk. No capitals: a row of them would read as a word of the screen.
    private const string Letters = "#dglsywropkqtubn123m45ae6z7";

    private static readonly ColorRgba[] s_colours =
    [
        new(20, 24, 36, 255), // Outline
        new(47, 107, 79, 255), // LeafShade
        new(78, 154, 63, 255), // Leaf
        new(166, 210, 90, 255), // LeafLight
        new(184, 134, 46, 255), // StrawShade
        new(230, 184, 74, 255), // Straw
        new(246, 221, 140, 255), // StrawLight
        new(180, 83, 31, 255), // CarrotShade
        new(232, 130, 46, 255), // Carrot
        new(247, 180, 94, 255), // CarrotLight
        new(154, 107, 63, 255), // Stake
        new(146, 100, 62, 255), // TuberShade
        new(185, 138, 85, 255), // Tuber
        new(221, 181, 124, 255), // TuberLight
        new(217, 200, 240, 255), // Blossom
        new(255, 243, 176, 255), // Pollen
        new(150, 40, 52, 255), // TomatoShade
        new(216, 67, 58, 255), // Tomato
        new(245, 144, 98, 255), // TomatoLight
        new(184, 90, 28, 255), // PumpkinShade
        new(224, 123, 40, 255), // Pumpkin
        new(247, 174, 74, 255), // PumpkinLight
        new(143, 163, 224, 255), // BudShade
        new(207, 224, 255, 255), // Petal
        new(242, 240, 224, 255), // White
        new(70, 42, 24, 255), // Soil
        new(152, 108, 66, 255), // SoilLight
    ];

    /// <summary>Gets the colour of an ink.</summary>
    public static ColorRgba ColourOf(CropInk ink) => s_colours[(int)ink];

    /// <summary>Gets the ink a drawing writes as <paramref name="letter"/>.</summary>
    /// <exception cref="ArgumentException">No ink is written with it.</exception>
    public static CropInk InkOf(char letter)
    {
        int ink = Letters.IndexOf(letter, StringComparison.Ordinal);
        return ink >= 0 ? (CropInk)ink : throw new ArgumentException($"No ink is written '{letter}'.", nameof(letter));
    }
}
