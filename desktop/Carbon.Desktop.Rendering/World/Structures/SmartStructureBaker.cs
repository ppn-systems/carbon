// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Context-aware 2.5D architectural geometry baker for walls, doors, and floors (ADR-047).
/// Eliminates grid seams, draws exposed-edge trim/drop-shadows only where geometry meets open air,
/// varies planks and flagstones deterministically by world coordinate, and renders doors oriented to
/// either East–West or North–South walls (auto-snapped or manually rotated via <c>[R]</c>).
/// </summary>
internal static partial class SmartStructureBaker
{
    // The shade under things that stand: the shared shadow colour of the look (#121628) in two steps.
    private static readonly ColorRgba s_contactNear = SunShadow.Shade(90);
    private static readonly ColorRgba s_contactFar = SunShadow.Shade(45);

    /// <summary>
    /// Bakes the stepped contact shade under a standing thing of a footprint, 0.9 of its width: draw it before the thing.
    /// </summary>
    public static void BakeContactShade(ChunkMeshBuilder builder, float x, float y, float s, int tilesWide, int tilesHigh)
    {
        float u = s / 32f;
        float width = tilesWide * s * 0.9f;
        float left = x + (((tilesWide * s) - width) * 0.5f);
        float foot = y + (tilesHigh * s) - (4f * u);
        builder.AddRectangle(new RectangleF(left, foot, width, 4f * u), s_contactNear);
        builder.AddRectangle(new RectangleF(left + (2f * u), foot + (4f * u), width - (4f * u), 3f * u), s_contactFar);
    }
}
