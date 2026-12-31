// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>The room a written plate takes over its head: the sign, its rows and its bar, from the bottom up.</summary>
internal static class PlateMeasure
{
    // Screen pixels a plate keeps from the sail beside its owner.
    private const float SailGap = 6f;

    /// <summary>Gets the plate's own place and the middle it is centred on, which a sail pushes aside.</summary>
    public static RectangleF Own(in NameplatePlate plate, out float centre)
    {
        OverlayScale scale = plate.Scale;
        float diamonds = plate.Marks * 2f;
        float width = plate.BarWidth > 0f ? plate.BarWidth + diamonds + scale.Line(3f) : 0f;
        float height = plate.BarWidth > 0f ? plate.BarHeight + scale.Line(2f) : 0f;
        if (plate.Title is not null)
        {
            float row = plate.TextWidth + (scale.Round(NameplatePlate.QuadPad) * 2f);
            width = MathF.Max(width, plate.BarWidth > 0f ? row : row + diamonds);
            height += plate.LineHeight + plate.RealmHeight + (plate.BarWidth > 0f ? scale.Round(NameplatePlate.RowGap - 1f) : 0f);
        }
        else if (plate.BarWidth <= 0f)
        {
            width = (diamonds * 0.5f) + scale.Round(4f);
            height = scale.Round(NameplatePlate.PipSize + 4f);
        }

        if (plate.Shows.Goal)
        {
            float sign = scale.Round((NameplatePlate.SignRadius * 2f) + 4f);
            width = MathF.Max(width, sign);
            height += sign;
        }

        centre = plate.CentreX;
        if (plate.Sail.Width > 0f)
        {
            centre = centre < plate.Sail.X + (plate.Sail.Width * 0.5f)
                ? MathF.Floor(MathF.Min(centre, plate.Sail.X - scale.Round(SailGap) - (width * 0.5f)))
                : MathF.Ceiling(MathF.Max(centre, plate.Sail.X + plate.Sail.Width + scale.Round(SailGap) + (width * 0.5f)));
        }

        return new RectangleF(MathF.Floor(centre - (width * 0.5f)), plate.Bottom - height, width, height);
    }
}
