// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>Paints the iron-bound chest of the sea (ADR-211 D4), crusted and half sunk in the sand.</summary>
internal static class SeaChestPainter
{
    public const int Width = 32;

    public const int Height = 28;

    /// <summary>The cell of the picture that lies on the middle of the chest's tile.</summary>
    public const int AnchorX = 16;

    public const int AnchorY = 16;

    public static void Paint(SeaSketch sketch)
    {
        ArgumentNullException.ThrowIfNull(sketch);
        SeaBedPieces.Drift(sketch, 16, 23, 14, 3);

        // The arched lid.
        sketch.Poly(SeaInk.Wood, new(5, 14), new(6, 8), new(10, 5), new(22, 5), new(26, 8), new(27, 14));
        sketch.Seal();
        sketch.Line(SeaInk.WoodPale, new Vector2(8, 7), new Vector2(24, 7), 2);
        sketch.Line(SeaInk.WoodDark, new Vector2(6, 11), new Vector2(26, 11));
        sketch.Settle();

        sketch.Rect(5, 14, 23, 10, SeaInk.WoodDark);
        sketch.Rect(6, 15, 21, 4, SeaInk.Wood);
        sketch.Seal();
        foreach (int band in (ReadOnlySpan<int>)[8, 23])
        {
            sketch.Rect(band, 5, 3, 19, SeaInk.Iron);
            sketch.Rect(band, 5, 1, 19, SeaInk.IronLit);
        }

        sketch.Rect(5, 13, 23, 2, SeaInk.Gold);
        sketch.Rect(14, 12, 6, 7, SeaInk.Gold);
        sketch.Rect(14, 12, 6, 2, SeaInk.GoldLit);
        sketch.Rect(16, 15, 2, 3, SeaInk.Hollow);
        sketch.Settle();
        SeaBedPieces.Drift(sketch, 7, 24, 7, 2);
        SeaBedPieces.Weed(sketch, 28, 24, 9);
    }
}
