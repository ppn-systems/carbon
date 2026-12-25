// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>
/// Paints the boat of a <see cref="BoatScene"/>: <see cref="DrawBehind"/> what lies on the water and what the sailor
/// stands before, <see cref="DrawFront"/> what stands before them.
/// </summary>
internal static class BoatPresenter
{
    /// <summary>Draws the wake, the water under the hull and the rig behind the sailor; call before the figure.</summary>
    public static void DrawBehind(GeometryBatch batch, BoatWake wake, in BoatScene scene)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (scene.Boat is not { } boat)
        {
            return;
        }

        bool detailed = batch.MinLineThickness > 0f;
        if (detailed)
        {
            BoatWakePainter.Draw(batch, wake, in scene);
        }

        BoatWaterPainter.DrawUnder(batch, in scene, detailed);
        if (detailed && scene.View == RigView.Back)
        {
            BoatFoamPainter.DrawCurls(batch, in scene); // the stem stands beyond the sailor
        }

        RidePainter.Draw(batch, boat.Behind, scene.Bones, scene.Hull, scene.View, scene.Mirrored, 1f, Alpha(in scene));
    }

    /// <summary>Draws the rig before the sailor and the water the hull throws up; call after the figure.</summary>
    public static void DrawFront(GeometryBatch batch, in BoatScene scene)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (scene.Boat is not { } boat)
        {
            return;
        }

        RidePainter.Draw(batch, boat.Front, scene.Bones, scene.Hull, scene.View, scene.Mirrored, 1f, Alpha(in scene));
        if (batch.MinLineThickness > 0f)
        {
            BoatWaterPainter.DrawTouching(batch, in scene);
            if (scene.View != RigView.Back)
            {
                BoatFoamPainter.DrawCurls(batch, in scene);
            }

            BoatFoamPainter.DrawDrops(batch, in scene);
        }
    }

    private static byte Alpha(in BoatScene scene) => (byte)MathF.Round(Math.Clamp(scene.Boarding.Rise * 1.6f, 0f, 1f) * 255f);
}
