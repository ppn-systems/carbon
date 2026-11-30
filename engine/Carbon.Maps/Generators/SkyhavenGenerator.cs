// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Props;

namespace Carbon.Maps.Generators;

/// <summary>
/// Deterministic generator for Skyhaven (Vân Thành), the floating starter sky citadel (ADR-050).
/// Keeps the entire walkable island plateau at a uniform <c>HeightLevel = 2</c> so movement across avenues,
/// gardens, and the South Airship Pier is never blocked by internal cliff edges, while stepping down cleanly
/// (<c>HeightLevel 2 → 1 → 0</c>) at the outer silver-stone sky rim into <see cref="BiomeType.SkyAbyss"/>.
/// </summary>
public sealed class SkyhavenGenerator : IWorldGenerator
{
    private static readonly Lazy<StructureCatalog> s_shippedStructures = new(StructureCatalog.LoadEmbedded);

    /// <summary>Default floating island radius in tiles.</summary>
    public const int IslandRadiusTiles = 42;

    /// <summary>Tile X of the South Airship Balloon dock in Skyhaven.</summary>
    public const int BalloonDockTileX = 0;

    /// <summary>Tile Y of the South Airship Balloon dock in Skyhaven.</summary>
    public const int BalloonDockTileY = 39;

    /// <inheritdoc/>
    public ulong Seed { get; }

    /// <inheritdoc/>
    public WorldGenSettings Settings { get; }

    /// <inheritdoc/>
    public StructureCatalog Structures { get; }

    /// <inheritdoc/>
    public PointOfInterestResolver? Landmarks => null;

    /// <inheritdoc/>
    public (int X, int Y) SpawnTile => (0, 0);

    /// <summary>Initializes a new instance of <see cref="SkyhavenGenerator"/>.</summary>
    public SkyhavenGenerator(ulong seed = 50501UL, float frequency = 0.02f, float tileSize = 32f, StructureCatalog? structures = null)
    {
        this.Seed = seed;
        this.Settings = new WorldGenSettings(seed, frequency, tileSize);
        this.Structures = structures ?? s_shippedStructures.Value;
    }

    /// <inheritdoc/>
    public Chunk2D GenerateChunk(int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
    {
        Chunk2D chunk = new(chunkX, chunkY);
        this.PopulateChunk(chunk, chunkX, chunkY, frequency, tileSize);
        return chunk;
    }

    /// <inheritdoc/>
    public void PopulateChunk(Chunk2D chunk, int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
    {
        ArgumentNullException.ThrowIfNull(chunk, nameof(chunk));
        chunk.Reset(chunkX, chunkY);

        float tileSizePx = tileSize ?? this.Settings.TileSize;
        int startX = chunkX * Chunk2D.Size;
        int startY = chunkY * Chunk2D.Size;

        for (int localY = 0; localY < Chunk2D.Size; localY++)
        {
            int wy = startY + localY;
            for (int localX = 0; localX < Chunk2D.Size; localX++)
            {
                int wx = startX + localX;
                MapTile tile = this.SampleTile(wx, wy, frequency);
                chunk.SetTile(localX, localY, tile);

                if (!tile.IsSolid && tile.Biome is BiomeType.BlossomWoods or BiomeType.LushPlains)
                {
                    this.TryAddGardenProp(chunk, localX, localY, wx, wy, tile.Biome, tileSizePx);
                }
            }
        }
    }

    /// <inheritdoc/>
    public void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0)
    {
    }

    /// <inheritdoc/>
    public void ReleaseStream(ulong stream)
    {
    }

    /// <inheritdoc/>
    public MapTile SampleTile(int worldX, int worldY) => this.SampleTile(worldX, worldY, null);

    /// <inheritdoc/>
    public MapTile SampleTile(int worldX, int worldY, float? frequency = null)
    {
        byte variant = (byte)(((uint)(worldX * 73856093) ^ (uint)(worldY * 19349663)) & 0xFF);

        // South Airship Pier extending cleanly out over the sky abyss (uniform HeightLevel 2).
        if (worldX is >= -2 and <= 2 && worldY is >= 28 and <= 43)
        {
            return new MapTile(BiomeType.BeachSand, 0.72f, 0.55f, 0.55f, IsSolid: false, variant, HeightLevel: 2);
        }

        int r2 = (worldX * worldX) + (worldY * worldY);
        float dist = MathF.Sqrt(r2);
        // Deterministic platform-independent organic coastline ripple.
        float invR2 = r2 > 0 ? 1f / r2 : 0f;
        float cos2 = ((worldX * worldX) - (worldY * worldY)) * invR2;
        float sin2 = 2f * worldX * worldY * invR2;
        float organicRipple = (cos2 * 2.0f) + (sin2 * 1.2f);
        float effectiveDist = dist - organicRipple;

        // Crescent Jade Ponds in the North gardens (leaving the North Avenue clear).
        if (worldY <= -5 && Math.Abs(worldX) >= 3 && dist is >= 11.5f and <= 15.5f)
        {
            return new MapTile(BiomeType.ShallowWater, 0.48f, 0.55f, 0.90f, IsSolid: false, variant, HeightLevel: 2);
        }

        // Entire walkable island plateau shares HeightLevel = 2 so no internal cliff edges block walking.
        if (effectiveDist <= 36.5f)
        {
            if ((Math.Abs(worldX) <= 7 && Math.Abs(worldY) <= 7)
                || ((Math.Abs(worldX) <= 1 || Math.Abs(worldY) <= 1) && dist <= 32f))
            {
                return new MapTile(BiomeType.BeachSand, 0.80f, 0.55f, 0.55f, IsSolid: false, variant, HeightLevel: 2);
            }

            BiomeType gardenBiome = (Math.Abs(worldX) >= 7 && Math.Abs(worldY) >= 7) || worldY < -10
                ? BiomeType.BlossomWoods
                : BiomeType.LushPlains;
            return new MapTile(gardenBiome, 0.75f, 0.55f, 0.68f, IsSolid: false, variant, HeightLevel: 2);
        }

        // Crisp 3-tile silver-stone cliff rim stepping down into the sky abyss (HeightLevel 1 -> 0).
        if (effectiveDist <= IslandRadiusTiles - 2.5f)
        {
            return new MapTile(BiomeType.AlpinePeaks, 0.52f, 0.45f, 0.45f, IsSolid: false, variant, HeightLevel: 1);
        }

        // Surrounding Deep Azure Sky Abyss.
        return new MapTile(BiomeType.SkyAbyss, 0.0f, 0.45f, 0.50f, IsSolid: true, variant, HeightLevel: 0);
    }

    private void TryAddGardenProp(
        Chunk2D chunk,
        int localX,
        int localY,
        int wx,
        int wy,
        BiomeType biome,
        float tileSizePx)
    {
        float dist = MathF.Sqrt((wx * wx) + (wy * wy));
        if (dist < 17f || dist > 32f || Math.Abs(wx) <= 3 || Math.Abs(wy) <= 3)
        {
            return;
        }

        uint hash = ((uint)wx * 73856093u) ^ ((uint)wy * 19349663u) ^ 0x9E3779B9u;
        hash ^= hash >> 16;
        hash *= 0x85EBCA6Bu;
        hash ^= hash >> 13;

        bool onTreeGrid = (Math.Abs(wx) % 5 == 2) && (Math.Abs(wy) % 5 == 2);
        if (onTreeGrid && (hash % 10u) < 7u)
        {
            bool sakura = biome == BiomeType.BlossomWoods || (hash & 1u) == 0u;
            MapPropType treeType = sakura ? MapPropType.CherryBlossomTree : MapPropType.OakTree;
            uint primary = sakura ? 0xF472B6FFu : 0x166534FFu;
            uint secondary = 0x5B3A29FFu;
            float cx = (wx + 0.5f) * tileSizePx;
            float cy = (wy + 0.5f) * tileSizePx;
            chunk.AddProp(new MapProp(
                treeType,
                PropCategory.Flora,
                new PropDestructibility(false, 120f, 120f, 99, false),
                localX,
                localY,
                cx,
                cy,
                32f,
                7.5f,
                34f,
                -20f,
                IsSolid: true,
                primary,
                secondary,
                1.0f));
        }
    }
}
