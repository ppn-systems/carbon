// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects.Skills;

/// <summary>The cone of the arcane wave.</summary>
internal static class ArcaneWavePainter
{
    public static void DrawArcaneNovaCone(GeometryBatch batch, Vector2 origin, float baseAngle, float progress, byte alpha)
    {
        float reach = 28f + (MathF.Pow(progress, 0.7f) * 140f);
        ColorRgba beamFill = new(34, 211, 238, (byte)(alpha * 0.42f));
        ColorRgba rimCol = new(165, 243, 252, alpha);

        Vector2 left = origin + (new Vector2(MathF.Cos(baseAngle - 0.58f), MathF.Sin(baseAngle - 0.58f)) * reach);
        Vector2 center = origin + (new Vector2(MathF.Cos(baseAngle), MathF.Sin(baseAngle)) * (reach * 1.08f));
        Vector2 right = origin + (new Vector2(MathF.Cos(baseAngle + 0.58f), MathF.Sin(baseAngle + 0.58f)) * reach);
        batch.FillTriangle(origin, left, center, beamFill);
        batch.FillTriangle(origin, center, right, beamFill);
        batch.DrawLine(left, center, rimCol, 2.5f);
        batch.DrawLine(center, right, rimCol, 2.5f);
        batch.FillCircle(center, 6f + ((1f - progress) * 8f), rimCol, 12);
    }
}
