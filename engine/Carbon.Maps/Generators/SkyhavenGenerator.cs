// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;

namespace Carbon.Maps.Generators;

/// <summary>
/// Deterministic generator for Skyhaven (Vân Thành), the floating starter sky citadel (ADR-050).
/// Produces a sculpted floating island plaza with cardinal avenues, garden quadrants, a South Airship Pier,
/// and surrounding <see cref="BiomeType.SkyAbyss"/> void.
/// </summary>
public sealed class SkyhavenGenerator : IWorldGenerator
{
    private static readonly Lazy<StructureCatalog> s_shippedStructures = new(StructureCatalog.LoadEmbedded);

    /// <summary>Default floating island radius in tiles.</summary>
    public const int IslandRadiusTiles = 27;

    /// <summary>Tile X of the South Airship Balloon dock in Skyhaven.</summary>
    public const int BalloonDockTileX = 0;

    /// <summary>Tile Y of the South Airship Balloon dock in Skyhaven.</summary>
    public const int BalloonDockTileY = 20;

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

        int startX = chunkX * Chunk2D.Size;
        int startY = chunkY * Chunk2D.Size;
        for (int localY = 0; localY < Chunk2D.Size; localY++)
        {
            for (int localX = 0; localX < Chunk2D.Size; localX++)
            {
                chunk.SetTile(localX, localY, this.SampleTile(startX + localX, startY + localY, frequency));
            }
        }
    }

    /// <inheritdoc/>
    public void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0)
    {
        // Skyhaven is suspended in open sky without procedural rivers.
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

        // South Airship / Balloon Pier extending out over the clouds.
        if (worldX is >= -2 and <= 2 && worldY is >= 14 and <= 22)
        {
            return new MapTile(BiomeType.BeachSand, 0.72f, 0.55f, 0.55f, IsSolid: false, variant, HeightLevel: 2);
        }

        int r2 = (worldX * worldX) + (worldY * worldY);

        // Central Citadel Plaza (-6..6) and cardinal avenues.
        if ((Math.Abs(worldX) <= 6 && Math.Abs(worldY) <= 6)
            || ((Math.Abs(worldX) <= 1 || Math.Abs(worldY) <= 1) && r2 <= 25 * 25))
        {
            return new MapTile(BiomeType.BeachSand, 0.75f, 0.55f, 0.55f, IsSolid: false, variant, HeightLevel: 2);
        }

        // Inner floating island lawns and blossom gardens.
        if (r2 <= 24 * 24)
        {
            BiomeType gardenBiome = Math.Abs(worldX) >= 7 && Math.Abs(worldY) >= 7
                ? BiomeType.BlossomWoods
                : BiomeType.LushPlains;
            return new MapTile(gardenBiome, 0.75f, 0.55f, 0.65f, IsSolid: false, variant, HeightLevel: 2);
        }

        // Outer rocky cliff terrace rim.
        if (r2 <= IslandRadiusTiles * IslandRadiusTiles)
        {
            return new MapTile(BiomeType.RedMesa, 0.58f, 0.50f, 0.45f, IsSolid: false, variant, HeightLevel: 1);
        }

        // Surrounding sky abyss.
        return new MapTile(BiomeType.SkyAbyss, 0.0f, 0.45f, 0.50f, IsSolid: true, variant, HeightLevel: 0);
    }
}
