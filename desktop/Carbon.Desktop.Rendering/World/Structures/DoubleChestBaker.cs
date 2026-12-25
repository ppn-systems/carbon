// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Storage;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>Bakes the halves of two chests drawn as one.</summary>
internal static class DoubleChestBaker
{
    private static readonly ColorRgba s_chestWood = new(146, 64, 14, 255);
    private static readonly ColorRgba s_chestWoodLight = new(180, 83, 9, 255);
    private static readonly ColorRgba s_chestBand = new(68, 64, 60, 255);
    private static readonly ColorRgba s_chestLock = new(251, 191, 36, 255);

    /// <summary>Bakes one half of a seamless paired double chest into <paramref name="builder"/>.</summary>
    public static void BakeHalf(ChunkMeshBuilder builder, float x, float y, float s, ChestHalfKind half)
    {
        StructureSurface target = new(builder, null, 255);
        float u = s / 32f;

        switch (half)
        {
            case ChestHalfKind.HorizontalLeft:
                BakeHorizontalChestHalf(in target, x, y, u, isLeft: true);
                break;

            case ChestHalfKind.HorizontalRight:
                BakeHorizontalChestHalf(in target, x, y, u, isLeft: false);
                break;

            case ChestHalfKind.VerticalTop:
                BakeVerticalChestHalf(in target, x, y, u, isTop: true);
                break;

            case ChestHalfKind.VerticalBottom:
                BakeVerticalChestHalf(in target, x, y, u, isTop: false);
                break;

            case ChestHalfKind.Standalone:
            default:
                break;
        }
    }

    private static void BakeHorizontalChestHalf(in StructureSurface t, float x, float y, float u, bool isLeft)
    {
        float bodyX = isLeft ? x + (4f * u) : x;
        float bodyW = 28f * u;

        t.Rect(bodyX, y + (8f * u), bodyW, 20f * u, s_chestWood);
        t.Rect(bodyX, y + (8f * u), bodyW, 6f * u, s_chestWoodLight);
        t.Rect(bodyX, y + (13.25f * u), bodyW, 1.5f * u, s_chestBand);

        // Top and bottom trims run continuously across the shared vertical edge.
        t.Rect(bodyX, y + (7.5f * u), bodyW, u, s_chestBand);
        t.Rect(bodyX, y + (27.5f * u), bodyW, u, s_chestBand);

        if (isLeft)
        {
            t.Rect(x + (3.5f * u), y + (7.5f * u), u, 21f * u, s_chestBand);
            t.Rect(x + (29.5f * u), y + (13f * u), 2.5f * u, 5f * u, s_chestLock);
        }
        else
        {
            t.Rect(x + (27.5f * u), y + (7.5f * u), u, 21f * u, s_chestBand);
            t.Rect(x, y + (13f * u), 2.5f * u, 5f * u, s_chestLock);
        }
    }

    private static void BakeVerticalChestHalf(in StructureSurface t, float x, float y, float u, bool isTop)
    {
        float bodyX = x + (4f * u);
        float bodyW = 24f * u;

        if (isTop)
        {
            t.Rect(bodyX, y + (8f * u), bodyW, 24f * u, s_chestWoodLight);
            t.Rect(bodyX, y + (31.25f * u), bodyW, 0.75f * u, s_chestBand);

            t.Rect(x + (3.5f * u), y + (7.5f * u), 25f * u, u, s_chestBand);
            t.Rect(x + (3.5f * u), y + (7.5f * u), u, 24.5f * u, s_chestBand);
            t.Rect(x + (27.5f * u), y + (7.5f * u), u, 24.5f * u, s_chestBand);

            t.Rect(x + (14f * u), y + (29.5f * u), 4f * u, 2.5f * u, s_chestLock);
        }
        else
        {
            t.Rect(bodyX, y, bodyW, 28f * u, s_chestWood);
            t.Rect(bodyX, y, bodyW, 0.75f * u, s_chestBand);

            t.Rect(x + (3.5f * u), y + (27.5f * u), 25f * u, u, s_chestBand);
            t.Rect(x + (3.5f * u), y, u, 28.5f * u, s_chestBand);
            t.Rect(x + (27.5f * u), y, u, 28.5f * u, s_chestBand);

            t.Rect(x + (14f * u), y, 4f * u, 2.5f * u, s_chestLock);
        }
    }
}
