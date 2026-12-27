// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.World.Terrain.Underground;

/// <summary>
/// The four landmarks of a cave, each four tiles wide and as high as the wall it is in: (x, y) below are from the top left
/// of the wall, 128 by 40.
/// </summary>
internal static class CaveLandmarkPainter
{
    private static readonly ColorRgba s_hollow = new(0x12, 0x11, 0x20);
    private static readonly ColorRgba s_bone = new(0xD8, 0xD2, 0xBE);
    private static readonly ColorRgba s_boneShade = new(0x8E, 0x88, 0x8C);
    private static readonly ColorRgba s_crystalDeep = new(0x3A, 0x45, 0x9C);
    private static readonly ColorRgba s_crystal = new(0x5F, 0x86, 0xE0);
    private static readonly ColorRgba s_crystalLit = new(0xC4, 0xE4, 0xFF);
    private static readonly ColorRgba s_root = new(0x5A, 0x44, 0x45);
    private static readonly ColorRgba s_rootLit = new(0x7E, 0x62, 0x58);
    private static readonly ColorRgba s_cap = new(0x2F, 0xB8, 0x9C);
    private static readonly ColorRgba s_capLit = new(0xB6, 0xF5, 0xDD);
    private static readonly ColorRgba s_water = new(0x4C, 0x86, 0xB8);
    private static readonly ColorRgba s_waterLit = new(0xB8, 0xDC, 0xF2);

    /// <summary>Paints what of the landmark lies on the canvas.</summary>
    public static void Paint(in TileCanvas canvas, in CaveLandmark landmark)
    {
        float x = landmark.TileX * TileCanvas.Side;
        float y = ((landmark.TileY + 1) * TileCanvas.Side) - RockPainter.Tall;
        switch (landmark.Kind)
        {
            case CaveLandmarkKind.GiantRibs:
                Ribs(in canvas, x, y);
                break;
            case CaveLandmarkKind.CrystalVein:
                Crystals(in canvas, x, y);
                break;
            case CaveLandmarkKind.GlowRoots:
                Roots(in canvas, x, y);
                break;
            case CaveLandmarkKind.ThinFall:
                Fall(in canvas, x, y);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(landmark), landmark.Kind, "Unknown landmark.");
        }
    }

    private static void Box(in TileCanvas canvas, float x, float y, float width, float height, ColorRgba color) =>
        canvas.Fill(x, y, x + width, y + height, color);

    // A spine along the top and five ribs that bow out from it and curve back in to a point, shorter towards the tail.
    private static void Ribs(in TileCanvas canvas, float x, float y)
    {
        Box(in canvas, x + 7.5f, y + 4.5f, 111f, 34.5f, s_hollow);
        for (int i = 0; i < 9; i++)
        {
            Box(in canvas, x + 10.5f + (i * 12f), y + 6f, 9f, 4.5f, s_bone);
            Box(in canvas, x + 13.5f + (i * 12f), y + 4.5f, 3f, 1.5f, s_bone);
            Box(in canvas, x + 10.5f + (i * 12f), y + 9f, 9f, 1.5f, s_boneShade);
        }

        for (int i = 0; i < 5; i++)
        {
            float at = x + 27f + (i * 21f);
            float deep = 1f - (i * 0.11f);
            Rib(in canvas, at, y + 10.5f, deep);
        }
    }

    // One rib as steps of bone: out to the left, down, and in again.
    private static void Rib(in TileCanvas canvas, float x, float y, float deep)
    {
        ReadOnlySpan<float> bow = [0f, -4.5f, -7.5f, -9f, -9f, -7.5f, -4.5f, 0f, 3f];
        for (int i = 0; i < bow.Length; i++)
        {
            float width = i < 6 ? 6f : (i < 8 ? 4.5f : 3f);
            float top = y + (i * 3f * deep);
            Box(in canvas, x + bow[i], top, width, 3f, s_bone);
            Box(in canvas, x + bow[i] + width, top + 1.5f, 1.5f, 3f, s_boneShade);
        }
    }

    // A seam of crystal running askew through the rock, with three clusters standing out of it.
    private static void Crystals(in TileCanvas canvas, float x, float y)
    {
        for (int i = 0; i < 14; i++)
        {
            float at = x + 9f + (i * 8f);
            float high = y + 27f - (i * 1.5f);
            Box(in canvas, at, high, 9f, 6f, s_crystalDeep);
            Box(in canvas, at, high + 1.5f, 9f, 1.5f, s_crystal);
        }

        Shard(in canvas, x + 27f, y + 33f, 18f);
        Shard(in canvas, x + 36f, y + 34.5f, 10.5f);
        Shard(in canvas, x + 63f, y + 28.5f, 24f);
        Shard(in canvas, x + 72f, y + 30f, 15f);
        Shard(in canvas, x + 55.5f, y + 30f, 12f);
        Shard(in canvas, x + 99f, y + 22.5f, 16.5f);
        Shard(in canvas, x + 108f, y + 21f, 9f);
    }

    private static void Shard(in TileCanvas canvas, float x, float foot, float height)
    {
        Box(in canvas, x, foot - height + 3f, 7.5f, height - 3f, s_crystal);
        Box(in canvas, x + 1.5f, foot - height, 4.5f, 3f, s_crystal);
        Box(in canvas, x + 4.5f, foot - height + 3f, 3f, height - 3f, s_crystalDeep);
        Box(in canvas, x + 1.5f, foot - height + 1.5f, 1.5f, height - 6f, s_crystalLit);
    }

    // Roots that come through the roof and split, with caps that give their own colour.
    private static void Roots(in TileCanvas canvas, float x, float y)
    {
        ReadOnlySpan<float> starts = [15f, 42f, 75f, 102f];
        for (int i = 0; i < starts.Length; i++)
        {
            float at = x + starts[i];
            float lean = (i & 1) == 0 ? 4.5f : -4.5f;
            Box(in canvas, at, y, 6f, 15f, s_root);
            Box(in canvas, at + lean, y + 13.5f, 4.5f, 12f, s_root);
            Box(in canvas, at + (lean * 2f), y + 24f, 3f, 12f, s_root);
            Box(in canvas, at, y, 1.5f, 15f, s_rootLit);
            Box(in canvas, at - lean, y + 12f, 3f, 9f, s_root);
        }

        Cap(in canvas, x + 25.5f, y + 34.5f, 15f);
        Cap(in canvas, x + 40.5f, y + 37.5f, 9f);
        Cap(in canvas, x + 60f, y + 21f, 12f);
        Cap(in canvas, x + 85.5f, y + 36f, 16.5f);
        Cap(in canvas, x + 112.5f, y + 24f, 10.5f);
    }

    private static void Cap(in TileCanvas canvas, float x, float y, float width)
    {
        Box(in canvas, x + (width * 0.5f) - 1.5f, y, 3f, 4.5f, s_boneShade);
        Box(in canvas, x, y - 3f, width, 3f, s_cap);
        Box(in canvas, x + 1.5f, y - 4.5f, width - 3f, 1.5f, s_cap);
        Box(in canvas, x + 1.5f, y - 3f, 3f, 1.5f, s_capLit);
    }

    // Water over a lip in the crest, three threads of it, into foam at the foot.
    private static void Fall(in TileCanvas canvas, float x, float y)
    {
        Box(in canvas, x + 45f, y, 39f, 39f, s_hollow);
        Box(in canvas, x + 51f, y, 27f, 4.5f, s_water);
        Box(in canvas, x + 51f, y, 27f, 1.5f, s_waterLit);
        Box(in canvas, x + 54f, y + 4.5f, 7.5f, 33f, s_water);
        Box(in canvas, x + 64.5f, y + 4.5f, 6f, 33f, s_water);
        Box(in canvas, x + 73.5f, y + 4.5f, 3f, 33f, s_water);
        Box(in canvas, x + 55.5f, y + 4.5f, 1.5f, 33f, s_waterLit);
        Box(in canvas, x + 66f, y + 13.5f, 1.5f, 18f, s_waterLit);
        Box(in canvas, x + 45f, y + 36f, 39f, 3f, s_waterLit);
        Box(in canvas, x + 42f, y + 39f, 46.5f, 1.5f, s_water);
    }
}
