// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Status.Sleep;

/// <summary>Where the sleep button and its reason stand: low in the middle, where a journey's cast bar would.</summary>
internal static class NightSleepLayout
{
    public const float Height = 36f;
    private const float Width = 260f;

    /// <summary>Gets the plate of the button, or of the line that says why not, on the HUD canvas.</summary>
    public static RectangleF Plate(int viewportWidth, int viewportHeight, float width = Width)
    {
        RectangleF bar = HudBarLayout.GetJourneyBarRect(viewportWidth, viewportHeight);
        return new RectangleF(MathF.Floor((viewportWidth - width) * 0.5f), bar.Y - (Height - bar.Height), width, Height);
    }
}
