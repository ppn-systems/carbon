// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Deterministic metadata for one Overworld cave entrance and its paired subterranean cavern pocket (ADR-076).
/// </summary>
/// <param name="Exists">Whether this cell contains a cave entrance.</param>
/// <param name="CellX">Owning <see cref="CaveEntranceResolver.CellSize"/> cell X.</param>
/// <param name="CellY">Owning <see cref="CaveEntranceResolver.CellSize"/> cell Y.</param>
/// <param name="TileX">World tile X of both the Overworld <c>CaveEntrance</c> and underground <c>CaveExit</c>.</param>
/// <param name="TileY">World tile Y of both the Overworld <c>CaveEntrance</c> and underground <c>CaveExit</c>.</param>
/// <param name="SurfaceBiome">Surface Overworld biome above the cavern.</param>
/// <param name="ZoneTier">Progression danger tier (<c>0..3</c>) at this world coordinate.</param>
public readonly record struct CaveEntranceSite(
    bool Exists,
    int CellX,
    int CellY,
    int TileX,
    int TileY,
    BiomeKind SurfaceBiome,
    byte ZoneTier)
{
    /// <summary>Gets the walkable subterranean spawn tile immediately south of the exit ladder.</summary>
    public (int X, int Y) UndergroundSpawnTile => (this.TileX, this.TileY + 1);

    /// <summary>Computes the world-space landing position when descending into the cavern.</summary>
    public (float X, float Y) GetUndergroundLandingPosition(float tileSize) =>
        (TileSpace.Middle(this.TileX, tileSize), (this.TileY + 1.25f) * tileSize);

    /// <summary>Computes the world-space return position on the Overworld in front of the cave mouth.</summary>
    public (float X, float Y) GetSurfaceReturnPosition(float tileSize) =>
        (TileSpace.Middle(this.TileX, tileSize), (this.TileY + 1.35f) * tileSize);
}
