// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Flight.Balloon;

/// <summary>The flame on the burner: the game's own pixel flame, high while it burns and a pilot light between.</summary>
internal static class BurnerFlame
{
    /// <summary>Draws the flame standing at <paramref name="mouth"/>, in cells of side <paramref name="cell"/>.</summary>
    public static void Draw(GeometryBatch batch, Vector2 mouth, float cell, float time, bool burning, bool still)
    {
        FlameShape shape = burning ? FlameShape.RiftTorch : FlameShape.Hearth;
        PixelFlame.Draw(batch, shape, mouth, cell, PixelFlame.PictureAt(time, 0f, still), lean: false, low: false);
    }
}
