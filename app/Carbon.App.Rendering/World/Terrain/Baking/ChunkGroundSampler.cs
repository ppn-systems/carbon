// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Carbon.App.Rendering.Common.Mines;
using Carbon.App.Rendering.World.Terrain.Shores.Edges;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Biomes;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.World.Terrain.Baking;

/// <summary>
/// The tiles of the chunk being baked, with a four-tile border, and the ground colour at each tile corner. Owned by one
/// baker; not thread-safe.
/// </summary>
internal sealed class ChunkGroundSampler
{
    private const int BakeBorder = 4;
    private const int BakeStride = Chunk2D.Size + (2 * BakeBorder);
    // Shores and seams run one tile past the chunk, so their corners do too.
    private const int CornerBorder = 1;
    private const int CornerStride = Chunk2D.Size + 1 + (2 * CornerBorder);

    private readonly MapTile[] _bakeTiles = new MapTile[BakeStride * BakeStride];
    private readonly TerrainSurface.Field[] _cornerFields = new TerrainSurface.Field[CornerStride * CornerStride];
    private readonly BiomeSurfaceStyle?[] _fallbackStyles = new BiomeSurfaceStyle?[byte.MaxValue + 1];

    // Corner colours per (surface kind, height) perspective: up to four tiles ask for each corner, nearly
    // always from one or two perspectives, so two slots per corner cache them for the bake.
    private readonly CornerSlot[] _cornerSlotsA = new CornerSlot[CornerStride * CornerStride];
    private readonly CornerSlot[] _cornerSlotsB = new CornerSlot[CornerStride * CornerStride];

    // Shore water is lifted towards the sandy shelf over about two tiles.
    private const float ShoreShelfBlend = 0.35f;

    // How much of a region's own colour its water takes; the rest is the water of the world above.
    private const float DeepWaterShare = 0.9f;

    // The corner key of the ground of the underworld, where the four lands are one mix.
    private const int DeepKind = 0x101;

    private readonly DeepGround _deepGround = new();
    private int _baseX;
    private int _baseY;

    /// <summary>Gets the lands of the underworld round the chunk; <see langword="null"/> for any other world.</summary>
    public DeepGround? Deep { get; private set; }

    /// <summary>Gets the tile at local coordinates of the chunk, up to four tiles outside it.</summary>
    public ref readonly MapTile Tile(int lx, int ly) => ref _bakeTiles[((ly + BakeBorder) * BakeStride) + lx + BakeBorder];

    /// <summary>Reads the chunk and its border, and forgets the colours of the last chunk.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Fill(Chunk2D chunk, ChunkWorld2D world)
    {
        int x0 = chunk.ChunkX * Chunk2D.Size;
        int y0 = chunk.ChunkY * Chunk2D.Size;
        _baseX = x0;
        _baseY = y0;
        this.Deep = world.Generator is UnderworldWorldGenerator ? _deepGround : null;
        if (world.Generator is UnderworldWorldGenerator under)
        {
            _deepGround.Begin(under, x0, y0);
        }

        for (int ly = -BakeBorder; ly < Chunk2D.Size + BakeBorder; ly++)
        {
            for (int lx = -BakeBorder; lx < Chunk2D.Size + BakeBorder; lx++)
            {
                _bakeTiles[((ly + BakeBorder) * BakeStride) + lx + BakeBorder] = (uint)lx < Chunk2D.Size && (uint)ly < Chunk2D.Size
                    ? chunk.GetTile(lx, ly)
                    : world.Ground.PeekTile(x0 + lx, y0 + ly);
            }
        }

        // What lies behind a cracked wall that stands is drawn as the rock around it (ADR-228 D11).
        if (world.Generator is ICavernPocketSites)
        {
            this.Close(world, x0, y0);
        }

        for (int cy = -CornerBorder; cy < CornerStride - CornerBorder; cy++)
        {
            for (int cx = -CornerBorder; cx < CornerStride - CornerBorder; cx++)
            {
                _cornerFields[CornerIndex(cx, cy)] = TerrainSurface.Sample(x0 + cx, y0 + cy);
            }
        }

        Array.Clear(_cornerSlotsA);
        Array.Clear(_cornerSlotsB);
    }

    private void Close(ChunkWorld2D world, int x0, int y0)
    {
        for (int ly = -BakeBorder; ly < Chunk2D.Size + BakeBorder; ly++)
        {
            for (int lx = -BakeBorder; lx < Chunk2D.Size + BakeBorder; lx++)
            {
                if (HiddenChambers.Hides(world, x0 + lx, y0 + ly))
                {
                    ref MapTile tile = ref _bakeTiles[((ly + BakeBorder) * BakeStride) + lx + BakeBorder];
                    tile = tile with { IsSolid = true, Elevation = 0.85f, HeightLevel = 2 };
                }
            }
        }
    }

    private static int CornerIndex(int cx, int cy) => ((cy + CornerBorder) * CornerStride) + cx + CornerBorder;

    private BiomeSurfaceStyle StyleOf(BiomeKind biome, IVectorArtLibrary? art)
    {
        if (art is not null && art.TryGetBiome((byte)biome, out CompiledBiomeArt? biomeArt))
        {
            return biomeArt.Ground.Surface;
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

    // Colour of the corner (cx, cy) (local corner coordinates, -1..33) as seen from a tile like `self`: the average
    // ground of the tiles sharing the corner that are the same land biome (or water) at the same height. Every such
    // tile computes the same value, so a biome is one smooth field while borders, cliffs and shores stay crisp.
    // Near land, water lifts towards a sandy shelf by how much of the surrounding 4x4 tiles is land.
    /// <summary>Gets the vertex colour of a corner as seen from a tile.</summary>
    public ColorRgba CornerColor(int cx, int cy, in MapTile self, IVectorArtLibrary? art) =>
        TerrainSurface.ToColor(this.CornerGround(cx, cy, in self, art));

    /// <summary>Gets the unclamped colour of a corner as seen from a tile.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public Vector3 CornerGround(int cx, int cy, in MapTile self, IVectorArtLibrary? art)
    {
        bool selfWater = WaterWading.IsWater(self.Biome);
        // Water of both depths blends; land only with its own biome.
        int kind = selfWater ? 0x100 : this.Deep is not null && DeepGround.IsLand(self.Biome) ? DeepKind : (int)self.Biome;
        int key = (((kind << 8) | self.HeightLevel) << 1) + 1;
        int index = CornerIndex(cx, cy);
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

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private Vector3 ComputeCornerGround(int cx, int cy, in MapTile self, bool selfWater, IVectorArtLibrary? art)
    {
        ref readonly TerrainSurface.Field field = ref _cornerFields[CornerIndex(cx, cy)];
        if (!selfWater && this.Deep is { } lands && DeepGround.IsLand(self.Biome))
        {
            Vector3 mixed = Vector3.Zero;
            for (int i = 0; i < DeepGround.Samples; i++)
            {
                mixed += TerrainSurface.Ground(
                    this.StyleOf(lands.Sample(_baseX + cx, _baseY + cy, i), art), self.HeightLevel, in field);
            }

            return mixed / DeepGround.Samples;
        }

        Vector3 sum = Vector3.Zero;
        float depthSum = 0f;
        int count = 0;
        for (int i = 0; i < 4; i++)
        {
            ref readonly MapTile t = ref this.Tile(cx - 1 + (i & 1), cy - 1 + (i >> 1));
            if (t.HeightLevel == self.HeightLevel && (selfWater ? WaterWading.IsWater(t.Biome) : t.Biome == self.Biome))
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
        if (!selfWater)
        {
            return c;
        }

        Vector3 shelf = ShoreShelf.Color;
        float shelfBlend = ShoreShelfBlend;
        if (this.Deep is { } under)
        {
            Vector3 water = Vector3.Zero;
            shelf = Vector3.Zero;
            shelfBlend = 0f;
            for (int i = 0; i < DeepGround.Samples; i++)
            {
                DeepLook look = DeepLooks.Of(under.Sample(_baseX + cx, _baseY + cy, i));
                water += look.Water;
                shelf += look.Shelf;
                shelfBlend += look.ShelfBlend;
            }

            float deepness = TerrainSurface.WaterDepthShade(count > 0 ? depthSum / count : WaterDepth.Of(self));
            c = Vector3.Lerp(c, water * (deepness / DeepGround.Samples), DeepWaterShare);
            shelf /= DeepGround.Samples;
            shelfBlend /= DeepGround.Samples;
        }

        int land = 0;
        for (int dy = -2; dy < 2; dy++)
        {
            for (int dx = -2; dx < 2; dx++)
            {
                land += WaterWading.IsWater(this.Tile(cx + dx, cy + dy).Biome) ? 0 : 1;
            }
        }

        // A straight shore puts 8 of the 16 tiles on the land side at the waterline, 4 one tile away.
        float shore = Math.Clamp(land / 7f, 0f, 1f);
        return Vector3.Lerp(c, shelf, shore * shore * shelfBlend);
    }

    private readonly record struct CornerSlot(int Key, Vector3 Value);
}
