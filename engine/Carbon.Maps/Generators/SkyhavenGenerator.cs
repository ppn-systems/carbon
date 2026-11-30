// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Props;

namespace Carbon.Maps.Generators;

/// <summary>
/// Deterministic generator for Skyhaven (Vân Thành), the grand floating starter sky citadel (ADR-050).
/// Synthesizes an organic multi-tiered floating island (<c>HeightLevel 3 → 2 → 1 → 0</c>) with a royal plaza,
/// crescent jade ponds, sakura &amp; oak gardens, a South Airship Pier extending over the sky abyss,
/// and surrounding <see cref="BiomeType.SkyAbyss"/> void.
/// </summary>
public sealed class SkyhavenGenerator : IWorldGenerator
{
    private static readonly Lazy<StructureCatalog> s_shippedStructures = new(StructureCatalog.LoadEmbedded);

    /// <summary>Default floating island radius in tiles (organic diameter ~92 tiles).</summary>
    public const int IslandRadiusTiles = 46;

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

        // South Airship Pier extending out over the clouds (walkable HeightLevel 2).
        if (worldX is >= -3 and <= 3 && worldY is >= 28 and <= 43)
        {
            return new MapTile(BiomeType.BeachSand, 0.72f, 0.55f, 0.55f, IsSolid: false, variant, HeightLevel: 2);
        }

        int r2 = (worldX * worldX) + (worldY * worldY);
        float dist = MathF.Sqrt(r2);
        // Deterministic platform-independent organic coastline ripple (no MathF.Sin/Cos/Atan2).
        float invR2 = r2 > 0 ? 1f / r2 : 0f;
        float cos2 = ((worldX * worldX) - (worldY * worldY)) * invR2;
        float sin2 = 2f * worldX * worldY * invR2;
        float organicRipple = (cos2 * 2.2f) + (sin2 * 1.4f);
        float effectiveDist = dist - organicRipple;

        // Tier 3 (Summit Citadel): Central Royal Plaza & Cardinal Avenues.
        if ((Math.Abs(worldX) <= 7 && Math.Abs(worldY) <= 7)
            || ((Math.Abs(worldX) <= 1 || Math.Abs(worldY) <= 1) && dist <= 32f))
        {
            return new MapTile(BiomeType.BeachSand, 0.85f, 0.55f, 0.55f, IsSolid: false, variant, HeightLevel: 3);
        }

        // Crescent Jade Ponds in the North gardens (leaving the North Avenue clear).
        if (worldY <= -4 && Math.Abs(worldX) >= 3 && dist is >= 11.5f and <= 16.5f)
        {
            return new MapTile(BiomeType.ShallowWater, 0.48f, 0.55f, 0.90f, IsSolid: false, variant, HeightLevel: 2);
        }

        // Tier 3 Inner Sanctuary Lawn around the summit plaza.
        if (effectiveDist <= 18f)
        {
            return new MapTile(BiomeType.LushPlains, 0.82f, 0.55f, 0.65f, IsSolid: false, variant, HeightLevel: 3);
        }

        // Tier 2 Middle Terrace: Sakura Blossom & Lush Gardens.
        if (effectiveDist <= 37f)
        {
            BiomeType gardenBiome = (Math.Abs(worldX) >= 7 && Math.Abs(worldY) >= 7) || worldY < -10
                ? BiomeType.BlossomWoods
                : BiomeType.LushPlains;
            return new MapTile(gardenBiome, 0.70f, 0.55f, 0.68f, IsSolid: false, variant, HeightLevel: 2);
        }

        // Tier 1 Outer Floating Cliff Rim (steep 2.5D cliff drop-off into the sky).
        if (effectiveDist <= IslandRadiusTiles - 2f)
        {
            return new MapTile(BiomeType.RedMesa, 0.52f, 0.50f, 0.45f, IsSolid: false, variant, HeightLevel: 1);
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
        // Keep central plaza, avenues, wall ring (r ~ 34..35), and pier completely clear.
        float dist = MathF.Sqrt((wx * wx) + (wy * wy));
        if (dist < 19f || dist > 32.5f || Math.Abs(wx) <= 3 || Math.Abs(wy) <= 3)
        {
            return;
        }

        uint hash = ((uint)wx * 73856093u) ^ ((uint)wy * 19349663u) ^ 0x9E3779B9u;
        hash ^= hash >> 16;
        hash *= 0x85EBCA6Bu;
        hash ^= hash >> 13;

        // Place spaced ornamental cherry blossom / oak trees and flower clusters.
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
