// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Storage;

namespace Carbon.Desktop.Rendering.World.Structures.Bakers;

/// <summary>Bakes the halves of two chests drawn as one.</summary>
internal static class DoubleChestBaker
{
    // The colours of resources/art/structures/wood_chest.cvg.json: the pair is the single chest drawn long.
    private static readonly ColorRgba s_outline = new(20, 24, 36, 255);
    private static readonly ColorRgba s_woodHigh = new(217, 138, 53, 255);
    private static readonly ColorRgba s_woodLight = new(180, 83, 9, 255);
    private static readonly ColorRgba s_wood = new(146, 64, 14, 255);
    private static readonly ColorRgba s_woodDark = new(95, 42, 13, 255);
    private static readonly ColorRgba s_iron = new(94, 99, 110, 255);
    private static readonly ColorRgba s_ironLight = new(183, 190, 202, 255);
    private static readonly ColorRgba s_gold = new(251, 191, 36, 255);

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

    // Every edge of a pair lies on an even unit, so that no line of it falls between two art pixels and is lost.

    // Side by side: the lid in three steps, a strap with rivets on each half and the lock over the join.
    private static void BakeHorizontalChestHalf(in StructureSurface t, float x, float y, float u, bool isLeft)
    {
        // Each half reaches the edge they share; the other side steps in like the single chest.
        float near = isLeft ? 2f : 0f;
        float far = isLeft ? 32f : 30f;
        Foot(in t, x + ((isLeft ? 4f : 24f) * u), y, u);
        Block(in t, x, y, u, isLeft ? 6f : 0f, 4f, 26f, 4f, s_outline);
        Block(in t, x, y, u, isLeft ? 4f : 0f, 8f, 28f, 2f, s_outline);
        Block(in t, x, y, u, near, 10f, far - near, 18f, s_outline);

        float left = isLeft ? 4f : 0f;
        float right = isLeft ? 32f : 28f;
        Block(in t, x, y, u, isLeft ? 8f : 0f, 6f, 24f, 2f, s_woodHigh);
        Block(in t, x, y, u, isLeft ? 6f : 0f, 8f, 26f, 2f, s_woodLight);
        Block(in t, x, y, u, left, 10f, right - left, 6f, s_wood);
        Block(in t, x, y, u, left, 18f, right - left, 8f, s_wood);
        Block(in t, x, y, u, isLeft ? 6f : 0f, 22f, 26f, 2f, s_woodDark);
        float side = isLeft ? 4f : 24f;
        ColorRgba tone = isLeft ? s_woodLight : s_woodDark;
        Block(in t, x, y, u, side, 10f, isLeft ? 2f : 4f, 6f, tone);
        Block(in t, x, y, u, side, 18f, isLeft ? 2f : 4f, 8f, tone);

        float strap = isLeft ? 8f : 20f;
        Block(in t, x, y, u, strap, 6f, 4f, 20f, s_iron);
        Block(in t, x, y, u, strap, 6f, 4f, 2f, s_ironLight);
        Block(in t, x, y, u, strap, 12f, 2f, 2f, s_ironLight);
        Block(in t, x, y, u, strap, 22f, 2f, 2f, s_ironLight);

        Block(in t, x, y, u, isLeft ? 26f : 0f, 12f, 6f, 10f, s_outline);
        Block(in t, x, y, u, isLeft ? 28f : 0f, 14f, 4f, 6f, s_gold);
        Block(in t, x, y, u, isLeft ? 30f : 0f, 16f, 2f, 2f, s_outline);
    }

    // One above the other: the upper half is the lid, the lower one runs down to the feet.
    private static void BakeVerticalChestHalf(in StructureSurface t, float x, float y, float u, bool isTop)
    {
        if (isTop)
        {
            Block(in t, x, y, u, 6f, 4f, 20f, 4f, s_outline);
            Block(in t, x, y, u, 4f, 8f, 24f, 2f, s_outline);
            Block(in t, x, y, u, 2f, 10f, 28f, 22f, s_outline);
            Block(in t, x, y, u, 8f, 6f, 16f, 2f, s_woodHigh);
            Block(in t, x, y, u, 6f, 8f, 20f, 2f, s_woodLight);
            Block(in t, x, y, u, 4f, 10f, 24f, 22f, s_woodLight);
            Block(in t, x, y, u, 24f, 10f, 4f, 22f, s_wood);
            Block(in t, x, y, u, 14f, 10f, 2f, 22f, s_wood);
            Band(in t, x, y, u, 18f);
            Block(in t, x, y, u, 10f, 28f, 12f, 4f, s_outline);
            Block(in t, x, y, u, 12f, 30f, 8f, 2f, s_gold);
        }
        else
        {
            Foot(in t, x + (4f * u), y, u);
            Foot(in t, x + (24f * u), y, u);
            Block(in t, x, y, u, 2f, 0f, 28f, 28f, s_outline);
            Block(in t, x, y, u, 4f, 0f, 24f, 20f, s_wood);
            Block(in t, x, y, u, 24f, 0f, 4f, 20f, s_woodDark);
            Block(in t, x, y, u, 14f, 0f, 2f, 20f, s_woodDark);
            Block(in t, x, y, u, 4f, 22f, 24f, 4f, s_wood);
            Block(in t, x, y, u, 4f, 22f, 2f, 4f, s_woodLight);
            Block(in t, x, y, u, 24f, 22f, 4f, 4f, s_woodDark);
            Band(in t, x, y, u, 8f);
            Block(in t, x, y, u, 10f, 0f, 12f, 6f, s_outline);
            Block(in t, x, y, u, 12f, 0f, 8f, 4f, s_gold);
            Block(in t, x, y, u, 14f, 0f, 4f, 2f, s_outline);
        }
    }

    // A strap across a chest seen along its length, with its two rivets.
    private static void Band(in StructureSurface t, float x, float y, float u, float top)
    {
        Block(in t, x, y, u, 4f, top, 24f, 4f, s_iron);
        Block(in t, x, y, u, 6f, top, 2f, 2f, s_ironLight);
        Block(in t, x, y, u, 24f, top, 2f, 2f, s_ironLight);
    }

    private static void Foot(in StructureSurface t, float left, float y, float u)
    {
        t.Rect(left - (2f * u), y + (26f * u), 8f * u, 6f * u, s_outline);
        t.Rect(left, y + (28f * u), 4f * u, 2f * u, s_woodDark);
    }

    // A rectangle in the 32 units of the tile.
    private static void Block(in StructureSurface t, float x, float y, float u, float left, float top, float wide, float high, ColorRgba colour) =>
        t.Rect(x + (left * u), y + (top * u), wide * u, high * u, colour);
}
