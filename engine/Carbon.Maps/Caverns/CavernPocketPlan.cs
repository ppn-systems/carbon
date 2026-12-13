// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;
using Carbon.Maps.Noise;
using Carbon.Primitives.Hashing;

namespace Carbon.Maps.Caverns;

/// <summary>
/// Precomputed, 100%-connected multi-chamber subterranean cavern layout around a single <see cref="CaveEntranceSite"/>
/// (ADR-076). Read queries (<see cref="TrySampleTile"/> and <see cref="CopyPropsForChunk"/>) perform zero heap allocations.
/// </summary>
internal sealed class CavernPocketPlan
{
    public const int HalfExtent = 80;
    public const int GridSize = HalfExtent * 2;

    private readonly CaveEntranceSite _site;
    private readonly MapTile[] _tiles;
    private readonly CavernPropEntry[] _props;

    private CavernPocketPlan(
        CaveEntranceSite site,
        MapTile[] tiles,
        CavernPropEntry[] props,
        bool hasGrandHall,
        (int TileX, int TileY) grandHallBossTile,
        (int TileX, int TileY) grandHallChestTile)
    {
        _site = site;
        _tiles = tiles;
        _props = props;
        this.HasGrandHall = hasGrandHall;
        this.GrandHallBossTile = grandHallBossTile;
        this.GrandHallChestTile = grandHallChestTile;
    }

    public bool HasGrandHall { get; }

    public (int TileX, int TileY) GrandHallBossTile { get; }

    public (int TileX, int TileY) GrandHallChestTile { get; }

    public bool TrySampleTile(int worldTileX, int worldTileY, out MapTile tile)
    {
        int lx = worldTileX - _site.TileX + HalfExtent;
        int ly = worldTileY - _site.TileY + HalfExtent;
        if ((uint)lx >= GridSize || (uint)ly >= GridSize)
        {
            tile = default;
            return false;
        }

        tile = _tiles[(ly * GridSize) + lx];
        return true;
    }

    public void CopyPropsForChunk(Chunk2D chunk, int chunkX, int chunkY)
    {
        for (int i = 0; i < _props.Length; i++)
        {
            ref readonly CavernPropEntry entry = ref _props[i];
            if (entry.ChunkX == chunkX && entry.ChunkY == chunkY)
            {
                chunk.AddProp(entry.Prop);
            }
        }
    }

    public static CavernPocketPlan Build(ulong seed, in CaveEntranceSite site, float tileSize)
    {
        ulong pocketSeed = SpatialHash.Hash(seed ^ 0xC47E9A1D5F0B3E21UL, site.CellX, site.CellY);
        FractalNoise2D floorNoise = new(pocketSeed ^ 0xBF58476D1CE4E5B9UL);

        MapTile[] tiles = CavernTopologyCarver.Carve(
            seed,
            pocketSeed,
            in site,
            floorNoise,
            out bool[] walkable,
            out byte[] heightLevels,
            out byte[] chamberKindAt,
            out bool hasGrandHall,
            out (int TileX, int TileY) grandHallBossTile,
            out (int TileX, int TileY) grandHallChestTile);
        CavernPropEntry[] props = CavernPropPopulator.Populate(
            seed,
            pocketSeed,
            in site,
            walkable,
            heightLevels,
            chamberKindAt,
            floorNoise,
            tileSize,
            hasGrandHall,
            grandHallBossTile,
            grandHallChestTile);

        return new CavernPocketPlan(site, tiles, props, hasGrandHall, grandHallBossTile, grandHallChestTile);
    }
}
