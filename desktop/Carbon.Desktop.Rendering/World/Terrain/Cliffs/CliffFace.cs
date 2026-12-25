// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using static Carbon.Desktop.Rendering.World.Terrain.ChunkTerrainRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>What hangs under the edge of a drop, straight or slanted: a rock face, or the curtain of a waterfall.</summary>
internal static class CliffFace
{
    /// <summary>Adds the face under the edge a-b.</summary>
    public static void Add(
        ChunkMeshBuilder builder, List<WaterfallEdge> waterfalls, Vector2 a, Vector2 b, bool isWater, int wtx, int wty,
        in CliffRock rock, ColorRgba ground)
    {
        if (isWater)
        {
            WaterfallPainter.Curtain(builder, waterfalls, a, b, wtx, wty);
            return;
        }

        CliffFacePainter.Add(builder, a, b, wtx, wty, in rock, ground);
    }
}
