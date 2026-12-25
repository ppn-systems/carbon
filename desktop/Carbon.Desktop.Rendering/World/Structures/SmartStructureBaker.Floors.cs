// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures;

internal static partial class SmartStructureBaker
{
    /// <summary>
    /// Bakes smart seamless floor tiles covering the full <c>32x32</c> tile area with zero grass gaps,
    /// deterministic plank/flagstone variation, exposed-edge trim, and directional bridge railings.
    /// </summary>
    public static void BakeFloor(
        ChunkMeshBuilder builder,
        int wtx,
        int wty,
        float x,
        float y,
        StructureKind floorType,
        ChunkWorld2D world,
        float s)
    {
        StructureSurface t = new(builder, null, 255);
        float u = s / 32f;

        if (floorType == StructureKind.WoodBridge)
        {
            BridgeBaker.Bake(in t, wtx, wty, x, y, s, u, world);
            return;
        }

        bool hasN = StructureNeighbours.HasFloorContinuity(world, wtx, wty - 1);
        bool hasE = StructureNeighbours.HasFloorContinuity(world, wtx + 1, wty);
        bool hasS = StructureNeighbours.HasFloorContinuity(world, wtx, wty + 1);
        bool hasW = StructureNeighbours.HasFloorContinuity(world, wtx - 1, wty);

        // Exposed drop shadows only outside the floored room perimeter
        if (!hasS)
        {
            t.Rect(x, y + s, s, 2.5f * u, new ColorRgba(0, 0, 0, 48));
        }

        if (!hasE)
        {
            t.Rect(x + s, y + (1f * u), 2f * u, s, new ColorRgba(0, 0, 0, 34));
        }

        if (floorType == StructureKind.StoneFloor)
        {
            PavingBaker.Bake(in t, wtx, wty, x, y, s, u, hasN, hasE, hasS, hasW, world);
        }
        else
        {
            PlankFloorBaker.Bake(in t, wtx, wty, x, y, s, u, hasN, hasE, hasS, hasW, isDeck: floorType == StructureKind.PlankDeck);
        }
    }
}
