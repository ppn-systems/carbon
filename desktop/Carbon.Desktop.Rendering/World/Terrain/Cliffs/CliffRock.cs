// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.World.Terrain.Cliffs;

/// <summary>The rock of one biome: the face, the lit edge, the seam and the grass-coloured lip.</summary>
internal readonly record struct CliffRock(ColorRgba Base, ColorRgba Lit, ColorRgba Seam, ColorRgba TuftLit)
{
    // Soil-coloured blueprint cliffs read as timber: pull the face most of the way towards stone.
    private const float StoneInTheRock = 0.6f;

    // Without art every ledge is the same neutral stone; with art the biome blueprint colours it.
    private static readonly CliffRock s_stone = From(
        new ColorRgba(116, 120, 130, 255), new ColorRgba(62, 66, 78, 255), new ColorRgba(172, 178, 188, 255));

    public static CliffRock For(BiomeKind biome, IVectorArtLibrary? art) =>
        art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt)
            ? From(Mix(biomeArt.CliffBase, s_stone.Base, StoneInTheRock), biomeArt.CliffShadow, biomeArt.CliffHighlight)
            : s_stone;

    public static ColorRgba Mix(ColorRgba from, ColorRgba to, float t) => new(
        (byte)(from.R + ((to.R - from.R) * t)),
        (byte)(from.G + ((to.G - from.G) * t)),
        (byte)(from.B + ((to.B - from.B) * t)),
        from.A);

    public static ColorRgba Scale(ColorRgba c, float by) => new(
        (byte)Math.Min(255f, c.R * by), (byte)Math.Min(255f, c.G * by), (byte)Math.Min(255f, c.B * by), c.A);

    private static CliffRock From(ColorRgba face, ColorRgba shadow, ColorRgba highlight) => new(
        face,
        Mix(face, new ColorRgba(255, 232, 188, 255), 0.2f),
        Mix(shadow, new ColorRgba(32, 30, 62, 255), 0.18f),
        new ColorRgba(highlight.R, highlight.G, highlight.B, 255));
}
