// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>A generator that counts how often the world asks it for tiles.</summary>
internal sealed class CountingGenerator(IWorldGenerator inner) : IWorldGenerator
{
    public int Asked { get; private set; }

    public ulong Seed => inner.Seed;

    public WorldGenerationConfig Settings => inner.Settings;

    public StructureCatalog Structures => inner.Structures;

    public PointOfInterestResolver? Landmarks => inner.Landmarks;

    public CaveEntranceResolver? Caves => inner.Caves;

    public StructureKind CavePortalKind => inner.CavePortalKind;

    public (int X, int Y) SpawnTile => inner.SpawnTile;

    public void PopulateChunk(Chunk2D chunk, int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
    {
        this.Asked++;
        inner.PopulateChunk(chunk, chunkX, chunkY, frequency, tileSize);
    }

    public void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0) =>
        inner.PrewarmHydrology(worldTileX, worldTileY, radiusTiles, stream);

    public void ReleaseStream(ulong stream) => inner.ReleaseStream(stream);

    public MapTile SampleTile(int worldX, int worldY, float? frequency = null)
    {
        this.Asked++;
        return inner.SampleTile(worldX, worldY, frequency);
    }

    public MapTile SampleTile(int worldX, int worldY)
    {
        this.Asked++;
        return inner.SampleTile(worldX, worldY);
    }
}
