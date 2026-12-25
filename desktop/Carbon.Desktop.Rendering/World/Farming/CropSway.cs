// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>
/// How far the heads of a plot's plants lean in the wind: one art pixel east while a gust is over the plot, so
/// neighbouring plots follow each other as the front passes. This is nature's sway and stays with reduced motion.
/// </summary>
internal static class CropSway
{
    private const float LeaningGust = 0.5f;

    /// <summary>Gets the lean in art pixels at <paramref name="position"/>; a still field, as on Low, never leans.</summary>
    public static int LeanAt(float time, Vector2 position, bool still) => !still && WindField.Gust(time, position) > LeaningGust ? 1 : 0;
}
