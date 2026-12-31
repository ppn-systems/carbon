// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Items;

/// <summary>
/// The stroke and detail of the enchant and forge effects: one low-resolution pixel is the batch's minimum stroke in
/// pixel mode; without the pixel target (Low preset) the effects stay still and motes are skipped.
/// </summary>
internal static class EffectDetail
{
    /// <summary>Gets the pixel size and quality to draw an effect with; the fallback is the pixel size without a pixel target.</summary>
    internal static (float Pixel, GraphicsQuality Quality) For(GeometryBatch batch, float fallbackPixel) =>
        batch.MinLineThickness > 0f
            ? (batch.MinLineThickness, GraphicsQuality.Medium)
            : (MathF.Max(0.5f, fallbackPixel), GraphicsQuality.Low);
}
