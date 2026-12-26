// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>
/// The side, in screen pixels, of one art pixel of the interface (ADR-188): one step finer than the world's, so an item of
/// eighteen units and a face in a portrait can still be told, and never finer than 2. It is 0 where the interface draws as
/// it did: with Pixel Art off and on the Low preset.
/// </summary>
internal static class InterfaceArtPixels
{
    /// <summary>The finest art pixel: below it nothing looks made of squares.</summary>
    public const int Finest = 2;

    /// <summary>Gets the side for a window of <paramref name="windowHeight"/> screen pixels.</summary>
    public static int For(DisplaySettings display, GraphicsQuality quality, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(display);
        if (!display.PixelArtMode || quality == GraphicsQuality.Low)
        {
            return 0;
        }

        int world = PixelArtPolicy.Resolve(enabled: true, display.PixelScaleChoice, windowHeight);
        return Math.Max(Finest, world - 1);
    }
}
