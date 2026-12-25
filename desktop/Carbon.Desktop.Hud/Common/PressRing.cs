// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Common;

/// <summary>The brass ring that grows out of a pressed slot, the same on the hotbar and the skill bar.</summary>
internal static class PressRing
{
    private const float Thickness = 2f;

    private static readonly ColorRgba s_brass = new(224, 202, 152);

    /// <summary>Draws the ring around <paramref name="rect"/> while the press of <paramref name="slot"/> lasts.</summary>
    internal static void Draw(GeometryBatch batch, SlotReactions reactions, int slot, in RectangleF rect, bool reduceMotion)
    {
        if (reactions.TryPressRing(slot, reduceMotion, out float grow, out float alpha))
        {
            RectangleF ring = new(rect.X - grow, rect.Y - grow, rect.Width + (grow * 2f), rect.Height + (grow * 2f));
            batch.DrawRectangle(ring, s_brass with { A = (byte)(255f * alpha) }, Thickness);
        }
    }
}
