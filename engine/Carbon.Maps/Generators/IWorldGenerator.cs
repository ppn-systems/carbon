// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;

namespace Carbon.Maps.Generators;

/// <summary>
/// Common contract for deterministic world terrain generators backing <see cref="Streaming.ChunkWorld2D"/> (ADR-050).
/// </summary>
public interface IWorldGenerator : ITileSource
{
    /// <summary>Gets the deterministic generation seed.</summary>
    ulong Seed { get; }

    /// <summary>Gets the world settings (seed, frequency, tile size).</summary>
    WorldGenerationConfig Settings { get; }

    /// <summary>Gets the building catalog used for landmark and settlement layout.</summary>
    StructureCatalog Structures { get; }

    /// <summary>Gets the landmark resolver if this generator places procedural POIs, otherwise <see langword="null"/>.</summary>
    PointOfInterestResolver? Landmarks { get; }

    /// <summary>Gets the cave resolver if this generator pairs with procedural cave portals, otherwise <see langword="null"/>.</summary>
    CaveEntranceResolver? Caves { get; }

    /// <summary>Gets the cave portal structure placed by this generator (<see cref="StructureKind.CaveEntrance"/>, <see cref="StructureKind.CaveExit"/>, or <see cref="StructureKind.None"/>).</summary>
    StructureKind CavePortalKind { get; }

    /// <summary>Gets the default world spawn coordinate in tile units.</summary>
    (int X, int Y) SpawnTile { get; }

    /// <summary>Generates a new populated <see cref="Chunk2D"/> at the given chunk coordinates.</summary>
    Chunk2D GenerateChunk(int chunkX, int chunkY, float? frequency = null, float? tileSize = null);

    /// <summary>Populates an existing or pooled <see cref="Chunk2D"/> in-place.</summary>
    void PopulateChunk(Chunk2D chunk, int chunkX, int chunkY, float? frequency = null, float? tileSize = null);

    /// <summary>Prewarms regional hydrology caches if applicable to this generator.</summary>
    void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0);

    /// <summary>Releases any per-stream generator caches associated with <paramref name="stream"/>.</summary>
    void ReleaseStream(ulong stream);

    /// <summary>Samples a single terrain tile at world tile coordinates.</summary>
    MapTile SampleTile(int worldX, int worldY, float? frequency = null);
}
