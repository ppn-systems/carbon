// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>The colours of a bank of lava in one land (docs/art/look.md, shores).</summary>
/// <param name="Bank">The bank.</param>
/// <param name="Dark">Its darker patches, roots and cracks.</param>
/// <param name="Lip">Its edge where the light from the upper left falls.</param>
/// <param name="Face">The low face seen where the land lies north of the lava.</param>
/// <param name="Thing">What lies in the bank.</param>
/// <param name="Singed">What is laid over the ground before the bank, darker and warmer.</param>
/// <param name="Detail">Which things those are.</param>
internal readonly record struct LavaShoreStyle(
    ColorRgba Bank, ColorRgba Dark, ColorRgba Lip, ColorRgba Face, ColorRgba Thing, ColorRgba Singed, LavaBankDetail Detail)
{
    /// <summary>Gets the shore of a land of the underworld.</summary>
    public static LavaShoreStyle Of(BiomeKind land)
    {
        if (land == BiomeKind.GlowcapForest)
        {
            return new(
                Rgb(0x3E522A), Rgb(0x1E1410), Rgb(0x7A9440), Rgb(0x2A1C14), Rgb(0x6CFFD4), Rgb(0x201606), LavaBankDetail.Roots);
        }

        if (land == BiomeKind.SunlessShore)
        {
            return new(
                Rgb(0x6A5244), Rgb(0x2A1A16), Rgb(0xA08470), Rgb(0x3A2820), Rgb(0xA8A4B0), Rgb(0x2A1206), LavaBankDetail.Mud);
        }

        return land == BiomeKind.CrystalForest
            ? new(Rgb(0x4C347A), Rgb(0x2A1A48), Rgb(0x9478D0), Rgb(0x32205A), Rgb(0xD0BCFF), Rgb(0x2A0A26), LavaBankDetail.Crystals)
            : new(Rgb(0x302A38), Rgb(0x141018), Rgb(0x74687E), Rgb(0x1C161E), Rgb(0x4A4252), Rgb(0x1E0804), LavaBankDetail.Basalt);
    }

    private static ColorRgba Rgb(uint hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
}
