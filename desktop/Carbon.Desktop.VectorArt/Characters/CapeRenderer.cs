// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// The cape a chest piece wears on the Cape bone.
/// </summary>
internal static class CapeRenderer
{
    internal static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        in BonePose capePose,
        Vector2 origin,
        float sx,
        float sy,
        bool isNorth,
        ushort chestId,
        IVectorArtLibrary? art,
        float hitFlash)
    {
        if (chestId == 0)
        {
            return;
        }

        (ColorRgba mainCol, ColorRgba lightCol, ColorRgba darkCol) = ResolveCapePalette(chestId, art);

        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Cape);
        Span<Vector2> outer = stackalloc Vector2[4];
        Span<Vector2> inner = stackalloc Vector2[4];
        float w = isNorth ? 8.4f : 7.4f;
        float tw = isNorth ? 6.2f : 5.4f;

        RigSpace.FillQuad(outer, pivot, capePose, origin, sx, sy, (-tw, -21.2f), (tw, -21.2f), (w, -4.4f), (-w, -4.4f));
        RigSpace.DrawOutlinedPoly(batch, outer, isNorth ? mainCol : darkCol, HitFlash.Apply(RigSpace.Outline, hitFlash * 0.45f), 1.1f * MathF.Abs(sx), hitFlash);

        RigSpace.FillQuad(inner, pivot, capePose, origin, sx, sy, (-3.6f, -20.6f), (3.6f, -20.6f), (4.8f, -5.6f), (-4.8f, -5.6f));
        batch.FillConvexPolygon(inner, HitFlash.Apply(isNorth ? lightCol : mainCol, hitFlash));
    }

    private static (ColorRgba Main, ColorRgba Light, ColorRgba Dark) ResolveCapePalette(ushort chestId, IVectorArtLibrary? art)
    {
        if (art is not null && art.TryGetItem(chestId, out CompiledItemVectorArt? itemArt) && itemArt.ArmorPrimaryColor.A > 0)
        {
            ColorRgba main = WornArmorModels.IsIronChestplate(chestId)
                ? new ColorRgba(220, 38, 38, 255)
                : itemArt.ArmorPrimaryColor;
            ColorRgba light = WornArmorModels.IsIronChestplate(chestId)
                ? new ColorRgba(248, 113, 113, 255)
                : (itemArt.ArmorSecondaryColor.A > 0 ? itemArt.ArmorSecondaryColor : itemArt.AccentColor);
            ColorRgba dark = new((byte)(main.R / 2), (byte)(main.G / 2), (byte)(main.B / 2), 255);
            return (main, light, dark);
        }

        if (WornArmorModels.IsIronChestplate(chestId))
        {
            return (new ColorRgba(220, 38, 38, 255), new ColorRgba(248, 113, 113, 255), new ColorRgba(127, 29, 29, 255));
        }

        return WornArmorModels.IsCrystalRobe(chestId)
            ? (new ColorRgba(67, 56, 202, 255), new ColorRgba(56, 189, 248, 255), new ColorRgba(30, 27, 75, 255))
            : (new ColorRgba(146, 64, 14, 255), new ColorRgba(217, 119, 6, 255), new ColorRgba(92, 40, 8, 255));
    }
}
