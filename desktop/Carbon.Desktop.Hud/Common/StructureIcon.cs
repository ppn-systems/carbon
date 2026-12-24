// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Common;

/// <summary>Draws a structure's vector art as an icon inside a station window.</summary>
internal static class StructureIcon
{
    /// <summary>Draws <paramref name="shapes"/> centred on <paramref name="center"/> at <paramref name="size"/> pixels.</summary>
    internal static void Draw(GeometryBatch batch, ReadOnlySpan<CompiledVectorShape> shapes, Vector2 center, float size)
    {
        // Structure art lives in a 32 x 32 tile box with its origin at the top-left corner.
        float scale = size / 32f;
        Vector2 origin = center - new Vector2(16f * scale, 16f * scale);
        BonePose pose = BonePose.Identity;
        for (int i = 0; i < shapes.Length; i++)
        {
            VectorRigRenderer.DrawShapeAt(batch, in shapes[i], in pose, origin, scale, scale, hitFlash: 0f, alpha: 255);
        }
    }
}
