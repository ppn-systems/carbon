// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Terrain.Shores.Edges;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>What colour the water takes a body to, and how far.</summary>
internal static class WaterTint
{
    /// <summary>How far a diver's colours go to the water of their depth.</summary>
    public const float Diving = 0.35f;

    /// <summary>The clear water of a hot spring lets as much of a body through as water this deep.</summary>
    public const float ClearDepth = 0.45f;

    /// <summary>The colour of the water of a hot spring.</summary>
    public static ColorRgba Spring { get; } = new(0x45, 0xAE, 0xB0);

    private const float Shallow = 110f / 255f;
    private const float Deepest = 190f / 255f;

    private static readonly BiomeSurfaceStyle s_fallback = BiomeSurfaceStyle.FromGround(new Vector3(56f, 155f, 184f));

    /// <summary>Gets how strong the water is over the part of a body under its surface, at a wading depth of 0 to 1.</summary>
    public static float Under(float depth) => float.Lerp(Shallow, Deepest, Math.Clamp(depth, 0f, 1f));

    /// <summary>
    /// Gets the colour of the water at a place: the shallow-water ground, lifted towards the sandy shelf where it is
    /// shallow, as the terrain bakes its shore, and towards the deep floor's ground the further <paramref name="down"/>.
    /// </summary>
    public static ColorRgba At(IVectorArtLibrary? art, Vector2 place, float tileSize, float depth, float down = 0f)
    {
        TerrainSurface.Field field = TerrainSurface.Sample(place.X / tileSize, place.Y / tileSize);
        float shelf = Math.Clamp((0.6f - depth) * 0.6f, 0f, 0.36f);
        Vector3 top = Vector3.Lerp(TerrainSurface.Ground(Style(art, BiomeKind.ShallowWater), 0, in field), ShoreShelf.Color, shelf);
        Vector3 floor = TerrainSurface.Ground(Style(art, BiomeKind.DeepOcean), 0, in field);
        return TerrainSurface.ToColor(Vector3.Lerp(top, floor, down), 255);
    }

    private static BiomeSurfaceStyle Style(IVectorArtLibrary? art, BiomeKind biome) =>
        art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? found) ? found.Ground.Surface : s_fallback;
}
