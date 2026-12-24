// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// The tiles of the chunk being baked, with a two-tile border, and the ground colour at each tile corner. Owned by one
/// baker; not thread-safe.
/// </summary>
internal sealed class ChunkGroundSampler
{
    private const int BakeBorder = 2;
    private const int BakeStride = Chunk2D.Size + (2 * BakeBorder);
    private const int CornerStride = Chunk2D.Size + 1;

    private readonly MapTile[] _bakeTiles = new MapTile[BakeStride * BakeStride];
    private readonly TerrainSurface.Field[] _cornerFields = new TerrainSurface.Field[CornerStride * CornerStride];
    private readonly BiomeSurfaceStyle?[] _fallbackStyles = new BiomeSurfaceStyle?[byte.MaxValue + 1];

    // Corner colours per (surface kind, height) perspective: up to four tiles ask for each corner, nearly
    // always from one or two perspectives, so two slots per corner cache them for the bake.
    private readonly CornerSlot[] _cornerSlotsA = new CornerSlot[CornerStride * CornerStride];
    private readonly CornerSlot[] _cornerSlotsB = new CornerSlot[CornerStride * CornerStride];

    // Shore water is lifted towards this sandy turquoise over about two tiles; land at the waterline darkens
    // (wet bank) over about one.
    private static readonly Vector3 s_shoreShelf = new(150f, 206f, 204f);
    private const float ShoreShelfBlend = 0.5f;
    private const float WetBankDarkening = 0.24f;

    /// <summary>Gets the tiles of the chunk and its border.</summary>
    public ReadOnlySpan<MapTile> Tiles => _bakeTiles;

    /// <summary>Gets the tile at local coordinates of the chunk, up to two tiles outside it.</summary>
    public ref readonly MapTile Tile(int lx, int ly) => ref _bakeTiles[((ly + BakeBorder) * BakeStride) + lx + BakeBorder];

    /// <summary>Reads the chunk and its border, and forgets the colours of the last chunk.</summary>
    public void Fill(Chunk2D chunk, ChunkWorld2D world)
    {
        int x0 = chunk.ChunkX * Chunk2D.Size;
        int y0 = chunk.ChunkY * Chunk2D.Size;
        for (int ly = -BakeBorder; ly < Chunk2D.Size + BakeBorder; ly++)
        {
            for (int lx = -BakeBorder; lx < Chunk2D.Size + BakeBorder; lx++)
            {
                _bakeTiles[((ly + BakeBorder) * BakeStride) + lx + BakeBorder] = (uint)lx < Chunk2D.Size && (uint)ly < Chunk2D.Size
                    ? chunk.GetTile(lx, ly)
                    : world.PeekTileAtWorld(x0 + lx, y0 + ly);
            }
        }

        for (int cy = 0; cy < CornerStride; cy++)
        {
            for (int cx = 0; cx < CornerStride; cx++)
            {
                _cornerFields[(cy * CornerStride) + cx] = TerrainSurface.Sample(x0 + cx, y0 + cy);
            }
        }

        Array.Clear(_cornerSlotsA);
        Array.Clear(_cornerSlotsB);
    }

    private BiomeSurfaceStyle StyleOf(BiomeKind biome, IVectorArtLibrary? art)
    {
        if (art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt))
        {
            return biomeArt.Surface;
        }

        // No blueprint: a flat style from the engine's biome colour, created once per biome.
        ref BiomeSurfaceStyle? slot = ref _fallbackStyles[(byte)biome];
        if (slot is null)
        {
            uint hex = BiomeProperties.Get(biome).ColorRgba;
            slot = BiomeSurfaceStyle.FromGround(new Vector3((hex >> 24) & 0xFF, (hex >> 16) & 0xFF, (hex >> 8) & 0xFF));
        }

        return slot;
    }

    // Colour of the corner (cx, cy) (local corner coordinates, 0..32) as seen from a tile of `self`'s kind:
    // the average ground of the tiles sharing the corner that are the same kind of surface (land or water) at
    // the same height. Every tile of that kind computes the same value, so ground blends smoothly across biome
    // borders while cliffs and shorelines stay crisp. Near the other kind, water lifts towards a sandy shelf
    // and land darkens (wet bank), by how much of the surrounding 4x4 tiles is the other kind.
    /// <summary>Gets the vertex colour of a corner as seen from a tile.</summary>
    public ColorRgba CornerColor(int cx, int cy, in MapTile self, IVectorArtLibrary? art) =>
        TerrainSurface.ToColor(this.CornerGround(cx, cy, in self, art));

    /// <summary>Gets the unclamped colour of a corner as seen from a tile.</summary>
    public Vector3 CornerGround(int cx, int cy, in MapTile self, IVectorArtLibrary? art)
    {
        bool selfWater = TerrainSurface.IsWater(self.Biome);
        int key = ((self.HeightLevel << 1) | (selfWater ? 1 : 0)) + 1;
        int index = (cy * CornerStride) + cx;
        ref CornerSlot a = ref _cornerSlotsA[index];
        if (a.Key == key)
        {
            return a.Value;
        }

        ref CornerSlot b = ref _cornerSlotsB[index];
        if (b.Key == key)
        {
            return b.Value;
        }

        Vector3 value = this.ComputeCornerGround(cx, cy, in self, selfWater, art);
        ref CornerSlot slot = ref a.Key == 0 ? ref a : ref b;
        slot = new CornerSlot(key, value);
        return value;
    }

    private Vector3 ComputeCornerGround(int cx, int cy, in MapTile self, bool selfWater, IVectorArtLibrary? art)
    {
        ref readonly TerrainSurface.Field field = ref _cornerFields[(cy * CornerStride) + cx];
        Vector3 sum = Vector3.Zero;
        float depthSum = 0f;
        int count = 0;
        for (int i = 0; i < 4; i++)
        {
            ref readonly MapTile t = ref this.Tile(cx - 1 + (i & 1), cy - 1 + (i >> 1));
            if (t.HeightLevel == self.HeightLevel && TerrainSurface.IsWater(t.Biome) == selfWater)
            {
                sum += TerrainSurface.Ground(this.StyleOf(t.Biome, art), t.HeightLevel, in field);
                depthSum += WaterDepth.Of(t);
                count++;
            }
        }

        Vector3 c = count > 0 ? sum / count : TerrainSurface.Ground(this.StyleOf(self.Biome, art), self.HeightLevel, in field);
        if (selfWater)
        {
            // Water darkens smoothly with depth (ADR-032), blended across corners like the ground colour.
            c *= TerrainSurface.WaterDepthShade(count > 0 ? depthSum / count : WaterDepth.Of(self));
        }
        int other = 0;
        for (int dy = -2; dy < 2; dy++)
        {
            for (int dx = -2; dx < 2; dx++)
            {
                other += TerrainSurface.IsWater(this.Tile(cx + dx, cy + dy).Biome) != selfWater ? 1 : 0;
            }
        }

        if (other == 0)
        {
            return c;
        }

        // A straight shore puts 8 of the 16 tiles on the other side at the waterline, 4 one tile away.
        float shore = Math.Clamp(other / 7f, 0f, 1f);
        return selfWater
            ? Vector3.Lerp(c, s_shoreShelf, shore * shore * ShoreShelfBlend)
            : c * (1f - (WetBankDarkening * shore * shore * shore));
    }

    private readonly record struct CornerSlot(int Key, Vector3 Value);
}
