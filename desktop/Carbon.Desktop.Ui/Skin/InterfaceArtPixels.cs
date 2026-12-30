// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Settings;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>
/// The side, in screen pixels, of one art pixel of the interface (ADR-188): one step finer than the world's, and no coarser
/// than the UI scale lets an item of eighteen units or a face in a portrait be told; never finer than 2. It is 0 where the
/// interface draws as it did: with Pixel Art off and on the Low preset.
/// </summary>
internal static class InterfaceArtPixels
{
    /// <summary>The finest art pixel: below it nothing looks made of squares.</summary>
    public const int Finest = 2;

    // Screen pixels of one art pixel for each unit of UI scale: more and an 18-unit icon is under nine cells across.
    private const float PerUiScale = 1.5f;

    /// <summary>Gets the side for a window of <paramref name="windowWidth"/> × <paramref name="windowHeight"/> screen pixels.</summary>
    public static int For(DisplaySettings display, GraphicsQuality quality, int windowWidth, int windowHeight)
    {
        ArgumentNullException.ThrowIfNull(display);
        if (!display.PixelArtMode || quality == GraphicsQuality.Low)
        {
            return 0;
        }

        int world = PixelArtPolicy.Resolve(enabled: true, display.PixelScaleChoice, windowHeight);
        int readable = (int)(UiScale.Resolve(display.UiScaleChoice, windowWidth, windowHeight) * PerUiScale);
        return Math.Max(Finest, Math.Min(world - 1, readable));
    }
}
