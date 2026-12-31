// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>Where each <see cref="PlatePlace"/> puts a plate, on whole pixels, and which of two is the better.</summary>
internal static class PlatePlaces
{
    // Units between the feet and a plate that had to go below them.
    private const float BelowGap = 4f;

    // The most of its width a plate steps aside.
    private const float AsideShare = 1f / 3f;

    /// <summary>
    /// Gets how good a place is, the best lowest: the order of the places, and behind all of those any place that covers a
    /// face.
    /// </summary>
    public static int Rank(PlatePlace place, bool coversFace) =>
        (place == PlatePlace.Right ? (int)PlatePlace.Left : (int)place) + (coversFace ? (int)PlatePlace.Below + 1 : 0);

    /// <summary>
    /// Gets the rectangle of a plate at <paramref name="place"/>, from its own place <paramref name="own"/> and the screen y
    /// of its owner's feet, and whether <paramref name="room"/> has it free. Aside is as far as it must be and no farther than
    /// a third of the width.
    /// </summary>
    public static bool TryTake(
        PlatePlace place, in RectangleF own, float feetY, PlateRoom room, OverlayScale scale, out RectangleF rect)
    {
        float row = own.Height + scale.Round(PlateRoom.Air);
        if (place is PlatePlace.Left or PlatePlace.Right)
        {
            float direction = place == PlatePlace.Left ? -1f : 1f;
            bool free = room.TryStepAside(in own, direction, MathF.Floor(own.Width * AsideShare), out float step);
            rect = own with { X = own.X + (direction * step) };
            return free;
        }

        rect = place switch
        {
            PlatePlace.Up => own with { Y = own.Y - row },
            PlatePlace.UpTwice => own with { Y = own.Y - (2f * row) },
            PlatePlace.Below => own with { Y = MathF.Floor(feetY + scale.Round(BelowGap)) },
            PlatePlace.Own or PlatePlace.None or PlatePlace.Left or PlatePlace.Right or _ => own,
        };
        return room.IsFree(in rect);
    }
}
