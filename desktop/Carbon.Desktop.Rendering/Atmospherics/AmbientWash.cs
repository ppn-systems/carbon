// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.OpenGL.States;
using Silk.NET.OpenGL;

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>The ambient pass without a light map: a rectangle that multiplies the whole view by the light colour.</summary>
internal static class AmbientWash
{
    /// <summary>Multiplies the destination by the source colour: ambient tinting.</summary>
    public static readonly BlendState Multiply = new(
        BlendingFactor.DstColor,
        BlendingFactor.Zero,
        BlendingFactor.Zero,
        BlendingFactor.One);

    /// <summary>Draws the rectangle; full light draws nothing.</summary>
    public static void Draw(GeometryBatch batch, Vector3 light, in ViewBounds view)
    {
        if (light.X > 0.995f && light.Y > 0.995f && light.Z > 0.995f)
        {
            return;
        }

        ColorRgba c = new((byte)(Math.Clamp(light.X, 0f, 1f) * 255f), (byte)(Math.Clamp(light.Y, 0f, 1f) * 255f), (byte)(Math.Clamp(light.Z, 0f, 1f) * 255f), 255);
        batch.FillRectangle(new RectangleF(view.MinX - 64f, view.MinY - 64f, view.MaxX - view.MinX + 128f, view.MaxY - view.MinY + 128f), c);
    }
}
