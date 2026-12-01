// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Graphics.Batching.Camera;

/// <summary>
/// The top-left-origin orthographic projection used for screen-space passes (HUD, menus, overlays). Each side is at
/// least one unit, so a minimized or 0x0 window yields a finite matrix instead of NaN/infinity uniforms.
/// </summary>
public static class ScreenProjection
{
    /// <summary>Creates the projection mapping <c>(0, 0)</c>–<c>(width, height)</c> to clip space, y pointing down.</summary>
    /// <param name="width">Canvas width in screen units (clamped to at least 1).</param>
    /// <param name="height">Canvas height in screen units (clamped to at least 1).</param>
    /// <returns>A finite orthographic projection matrix.</returns>
    public static Matrix4x4 TopLeft(float width, float height) =>
        Matrix4x4.CreateOrthographicOffCenter(0f, MathF.Max(1f, width), MathF.Max(1f, height), 0f, -1f, 1f);
}
