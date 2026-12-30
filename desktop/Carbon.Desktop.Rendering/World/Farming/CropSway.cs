// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>
/// How far the heads of a plot's plants lean in the wind: one cell east while a gust is over the plot, so
/// neighbouring plots follow each other as the front passes. This is nature's sway and stays with reduced motion.
/// </summary>
internal static class CropSway
{
    private const float LeaningGust = 0.5f;

    /// <summary>Gets the lean in cells at <paramref name="position"/>; a still field, as on Low, never leans.</summary>
    public static int LeanAt(in WindField wind, Vector2 position, bool still) => !still && wind.Gust(position) > LeaningGust ? 1 : 0;
}
