// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Maps.Building.Storage;

namespace Carbon.Desktop.Rendering.World.Structures;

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

    // Side by side: the lid in three steps, a strap with rivets on each half and the lock over the join.
    private static void BakeHorizontalChestHalf(in StructureSurface t, float x, float y, float u, bool isLeft)
    {
        // Each half reaches the edge they share; the other side steps in like the single chest.
        float near = isLeft ? 2f : 0f;
        float far = isLeft ? 32f : 30f;
        Foot(in t, x + ((isLeft ? 4f : 23f) * u), y, u);
        Step(in t, x, y, u, near, far, 5f, isLeft ? 4f : 0f, isLeft ? 0f : 4f);
        Step(in t, x, y, u, near, far, 8f, isLeft ? 1f : 0f, isLeft ? 0f : 1f);
        Block(in t, x, y, u, near, 11f, far - near, 18f, s_outline);

        float left = isLeft ? 3f : 0f;
        float right = isLeft ? 32f : 29f;
        Block(in t, x, y, u, isLeft ? 7f : 0f, 6f, 25f, 2f, s_woodHigh);
        Block(in t, x, y, u, isLeft ? 4f : 0f, 8f, 28f, 3f, s_woodLight);
        Block(in t, x, y, u, left, 11f, right - left, 5f, s_wood);
        Block(in t, x, y, u, left, 18f, right - left, 9f, s_wood);
        Block(in t, x, y, u, left, 16f, right - left, 2f, s_outline);
        Block(in t, x, y, u, isLeft ? 5f : 0f, 22f, isLeft ? 27f : 25f, 1f, s_woodDark);
        if (isLeft)
        {
            Block(in t, x, y, u, 3f, 11f, 2f, 5f, s_woodLight);
            Block(in t, x, y, u, 3f, 18f, 2f, 9f, s_woodLight);
        }
        else
        {
            Block(in t, x, y, u, 25f, 11f, 4f, 5f, s_woodDark);
            Block(in t, x, y, u, 25f, 18f, 4f, 9f, s_woodDark);
        }

        float strap = isLeft ? 9f : 20f;
        Block(in t, x, y, u, strap, 6f, 3f, 21f, s_iron);
        Block(in t, x, y, u, strap, 6f, 3f, 2f, s_ironLight);
        Block(in t, x, y, u, strap + 0.5f, 12f, 2f, 2f, s_ironLight);
        Block(in t, x, y, u, strap + 0.5f, 23f, 2f, 2f, s_ironLight);

        float lockAt = isLeft ? 29f : 0f;
        Block(in t, x, y, u, isLeft ? lockAt - 1f : lockAt, 13f, 4f, 8f, s_outline);
        Block(in t, x, y, u, lockAt, 14f, 3f, 6f, s_gold);
        Block(in t, x, y, u, isLeft ? 31f : 0f, 16f, 1f, 3f, s_outline);
    }

    // One above the other: the upper half is the lid, the lower one runs down to the feet.
    private static void BakeVerticalChestHalf(in StructureSurface t, float x, float y, float u, bool isTop)
    {
        if (isTop)
        {
            Step(in t, x, y, u, 2f, 30f, 5f, 4f, 4f);
            Step(in t, x, y, u, 2f, 30f, 8f, 1f, 1f);
            Block(in t, x, y, u, 2f, 11f, 28f, 21f, s_outline);
            Block(in t, x, y, u, 7f, 6f, 18f, 2f, s_woodHigh);
            Block(in t, x, y, u, 4f, 8f, 24f, 3f, s_woodLight);
            Block(in t, x, y, u, 3f, 11f, 26f, 21f, s_woodLight);
            Block(in t, x, y, u, 25f, 11f, 4f, 21f, s_wood);
            Block(in t, x, y, u, 15f, 11f, 1f, 21f, s_wood);
            Band(in t, x, y, u, 18f);
            Block(in t, x, y, u, 13f, 28f, 6f, 4f, s_outline);
            Block(in t, x, y, u, 14f, 29f, 4f, 3f, s_gold);
            Block(in t, x, y, u, 15f, 31f, 2f, 1f, s_outline);
        }
        else
        {
            Foot(in t, x + (4f * u), y, u);
            Foot(in t, x + (23f * u), y, u);
            Block(in t, x, y, u, 2f, 0f, 28f, 29f, s_outline);
            Block(in t, x, y, u, 3f, 0f, 26f, 20f, s_wood);
            Block(in t, x, y, u, 25f, 0f, 4f, 20f, s_woodDark);
            Block(in t, x, y, u, 15f, 0f, 1f, 20f, s_woodDark);
            Block(in t, x, y, u, 3f, 21f, 26f, 7f, s_wood);
            Block(in t, x, y, u, 3f, 21f, 2f, 7f, s_woodLight);
            Block(in t, x, y, u, 25f, 21f, 4f, 7f, s_woodDark);
            Band(in t, x, y, u, 8f);
            Block(in t, x, y, u, 13f, 0f, 6f, 4f, s_outline);
            Block(in t, x, y, u, 14f, 0f, 4f, 3f, s_gold);
            Block(in t, x, y, u, 15f, 0f, 2f, 2f, s_outline);
        }
    }

    // One row of the stepped top: the outline of a step, in from the body by this many units on each side.
    private static void Step(in StructureSurface t, float x, float y, float u, float near, float far, float top, float inNear, float inFar) =>
        Block(in t, x, y, u, near + inNear, top, far - near - inNear - inFar, 3f, s_outline);

    // A strap across a chest seen along its length, with its two rivets.
    private static void Band(in StructureSurface t, float x, float y, float u, float top)
    {
        Block(in t, x, y, u, 3f, top, 26f, 3f, s_iron);
        Block(in t, x, y, u, 6f, top + 0.5f, 2f, 2f, s_ironLight);
        Block(in t, x, y, u, 24f, top + 0.5f, 2f, 2f, s_ironLight);
    }

    private static void Foot(in StructureSurface t, float left, float y, float u)
    {
        t.Rect(left - u, y + (26f * u), 7f * u, 5f * u, s_outline);
        t.Rect(left, y + (27f * u), 5f * u, 3f * u, s_woodDark);
    }

    // A rectangle in the 32 units of the tile.
    private static void Block(in StructureSurface t, float x, float y, float u, float left, float top, float wide, float high, ColorRgba colour) =>
        t.Rect(x + (left * u), y + (top * u), wide * u, high * u, colour);
}
