// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Rift;
using Carbon.Maps.Tower;

namespace Carbon.Maps.Generators;

/// <summary>
/// Deterministic terrain of the arena worlds: bare stone arenas in solid void, laid out for the challenge tower
/// (ADR-095 D2) or for party rifts (ADR-106 D2).
/// </summary>
public sealed class TowerGenerator : IWorldGenerator
{
    private static readonly MapTile s_floor = new(BiomeKind.Cavern, 0.5f, 0.3f, 0.2f, IsSolid: false, Variant: 0, HeightLevel: 1);
    private static readonly MapTile s_void = new(BiomeKind.SkyAbyss, 0f, 0.3f, 0.2f, IsSolid: true, Variant: 0);

    private readonly bool _isRift;

    /// <summary>Initializes a new instance of the <see cref="TowerGenerator"/> class.</summary>
    public TowerGenerator(ulong seed, float frequency, float tileSize, StructureCatalog structures, bool rift = false)
    {
        _isRift = rift;
        ArgumentNullException.ThrowIfNull(structures);
        this.Seed = seed;
        this.Settings = new WorldGenerationConfig(seed, frequency, tileSize);
        this.Structures = structures;
    }

    /// <inheritdoc/>
    public ulong Seed { get; }

    /// <inheritdoc/>
    public WorldGenerationConfig Settings { get; }

    /// <inheritdoc/>
    public StructureCatalog Structures { get; }

    /// <inheritdoc/>
    public PointOfInterestResolver? Landmarks => null;

    /// <inheritdoc/>
    public CaveEntranceResolver? Caves => null;

    /// <inheritdoc/>
    public StructureKind CavePortalKind => StructureKind.None;

    /// <inheritdoc/>
    public (int X, int Y) SpawnTile => _isRift ? RiftArenaLayout.GetEntryTile(0, 0, 0) : TowerArenaLayout.GetEntryTile(0);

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
        ArgumentNullException.ThrowIfNull(chunk);
        chunk.Reset(chunkX, chunkY);
        int startX = chunkX * Chunk2D.Size;
        int startY = chunkY * Chunk2D.Size;
        for (int y = 0; y < Chunk2D.Size; y++)
        {
            for (int x = 0; x < Chunk2D.Size; x++)
            {
                chunk.SetTile(x, y, this.SampleTile(startX + x, startY + y));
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
    public MapTile SampleTile(int worldX, int worldY, float? frequency = null) =>
        (_isRift ? RiftArenaLayout.TryGetRoom(worldX, worldY, out _, out _) : TowerArenaLayout.TryGetArena(worldX, worldY, out _))
            ? s_floor
            : s_void;

    MapTile ITileSource.SampleTile(int worldX, int worldY) => this.SampleTile(worldX, worldY);
}
