// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Common.LightingAndWeather;

/// <summary>The colour of the ground under a point, for what is made of it: heaps, clods, dust, cracks.</summary>
internal static class GroundColour
{
    private static readonly ColorRgba s_plain = new(110, 104, 92, 255);

    /// <summary>Gets the ground colour of the tile under <paramref name="position"/>; a plain one for a biome without art.</summary>
    public static ColorRgba At(IWorldTerrainView terrain, IVectorArtLibrary? art, Vector2 position)
    {
        float tile = terrain.ChunkWorld.TileSize;
        byte biome = (byte)terrain.ChunkWorld.Ground.PeekTile((int)MathF.Floor(position.X / tile), (int)MathF.Floor(position.Y / tile)).Biome;
        return art is not null && art.TryGetBiome(biome, out CompiledBiomeArt? look) ? look.Ground.Color : s_plain;
    }
}
