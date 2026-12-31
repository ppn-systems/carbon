// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Common;

/// <summary>Paints one rig of a ride, an animal or a boat, in a pose that is already decided.</summary>
internal static class RidePainter
{
    /// <summary>Draws <paramref name="rig"/> with its feet, or waterline, at <paramref name="origin"/>.</summary>
    public static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        ReadOnlySpan<BonePose> bones,
        Vector2 origin,
        RigView view,
        bool mirrored,
        float heightScale,
        byte alpha)
    {
        if (alpha == 0)
        {
            return;
        }

        float scale = rig.WorldHeight / rig.DesignHeight;
        ShapeColouring colouring = new(0f, alpha);
        RigFigure figure = new(rig, bones, origin, new Vector2(mirrored ? -scale : scale, scale * heightScale), view, in colouring);
        RigPass.Draw(batch, in figure, rig.Shapes);
    }
}
