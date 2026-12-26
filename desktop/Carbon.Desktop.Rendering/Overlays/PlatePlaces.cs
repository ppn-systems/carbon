// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>Where each <see cref="PlatePlace"/> puts a plate.</summary>
internal static class PlatePlaces
{
    // Units between the feet and a plate that had to go below them.
    private const float BelowGap = 4f;

    /// <summary>
    /// Gets the rectangle of a plate at <paramref name="place"/>, from its own place <paramref name="own"/> and the screen y
    /// of its owner's feet. It stands on whole pixels.
    /// </summary>
    public static RectangleF Rect(PlatePlace place, in RectangleF own, float feetY, OverlayScale scale) => place switch
    {
        PlatePlace.Up => own with { Y = own.Y - own.Height },
        PlatePlace.UpTwice => own with { Y = own.Y - (2f * own.Height) },
        PlatePlace.Left => own with { X = own.X - MathF.Floor(own.Width * 0.5f) },
        PlatePlace.Right => own with { X = own.X + MathF.Floor(own.Width * 0.5f) },
        PlatePlace.Below => own with { Y = MathF.Floor(feetY + scale.Round(BelowGap)) },
        PlatePlace.Own or PlatePlace.None or _ => own,
    };
}
