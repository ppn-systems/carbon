// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>The rock of one biome: the face, the lit edge and the seam.</summary>
internal readonly record struct CliffRock(ColorRgba Base, ColorRgba Lit, ColorRgba Seam)
{
    // Soil-coloured blueprint cliffs read as timber: pull the face most of the way towards stone.
    private const float StoneInTheRock = 0.6f;

    // Without art every ledge is the same neutral stone; with art the biome blueprint colours it.
    private static readonly CliffRock s_stone = From(
        new ColorRgba(116, 120, 130, 255), new ColorRgba(62, 66, 78, 255));

    public static CliffRock For(BiomeKind biome, IVectorArtLibrary? art) =>
        art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt)
            ? From(ColorRgba.MixKeepingAlpha(biomeArt.Cliff.Base, s_stone.Base, StoneInTheRock), biomeArt.Cliff.Shadow)
            : s_stone;

    public static ColorRgba Scale(ColorRgba c, float by) => new(
        (byte)Math.Min(255f, c.R * by), (byte)Math.Min(255f, c.G * by), (byte)Math.Min(255f, c.B * by), c.A);

    private static CliffRock From(ColorRgba face, ColorRgba shadow) => new(
        face,
        ColorRgba.MixKeepingAlpha(face, new ColorRgba(255, 232, 188, 255), 0.2f),
        ColorRgba.MixKeepingAlpha(shadow, new ColorRgba(32, 30, 62, 255), 0.18f));
}
