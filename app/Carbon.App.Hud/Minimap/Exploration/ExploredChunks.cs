// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Hud.Minimap.Land;
using Carbon.App.Hud.Minimap.Pins;
using Carbon.App.VectorArt;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;

namespace Carbon.App.Hud.Minimap.Exploration;

/// <summary>
/// The ground of the bound map: bakes the chunks around the player, re-bakes the ones that changed and collects the
/// landmarks seen on the way.
/// </summary>
internal sealed class ExploredChunks
{
    /// <summary>Default chunk radius recorded around the player as explored.</summary>
    public const int DefaultExploreRadiusChunks = 3;

    private readonly MapChanges _changes;
    private readonly HashSet<long> _stale = new();

    // Outposts whose banner was seen standing since the map was bound: one gone from there has fallen.
    private readonly HashSet<long> _banners = new();
    private ExploredMapData _map = new();
    private bool _savedComing;
    private int _lastCaptureChunkX = int.MinValue;
    private int _lastCaptureChunkY = int.MinValue;

    public ExploredChunks(MapChanges changes) => _changes = changes;

    /// <summary>Gets the number of explored chunks.</summary>
    public int Count => _map.Chunks.Count;

    /// <summary>Gets all permanently discovered landmarks.</summary>
    public IReadOnlyList<MapLandmark> Landmarks => _map.PoisReadOnly;

    /// <summary>Gets a counter that steps whenever another world or character is bound.</summary>
    public int BindVersion { get; private set; }

    /// <summary>Marks a place seen outside the baking of chunks; <see langword="false"/> when the tile is marked already.</summary>
    public bool Mark(int tileX, int tileY, MapLandmarkKind kind) => _map.AddPoi(tileX, tileY, kind);

    /// <summary>Takes the mark off a tile; <see langword="false"/> when it has none.</summary>
    public bool Unmark(int tileX, int tileY) => _map.RemovePoi(tileX, tileY);

    /// <summary>
    /// Starts on the empty map of another world. While <paramref name="savedComing"/>, its saved part is still being
    /// read.
    /// </summary>
    public void Start(ExploredMapData map, bool savedComing)
    {
        _map = map;
        _banners.Clear();
        _savedComing = savedComing;
        _stale.Clear();
        _lastCaptureChunkX = int.MinValue;
        _lastCaptureChunkY = int.MinValue;
        this.BindVersion++;
    }

    /// <summary>Goes on with the saved map, which has what was seen meanwhile on top.</summary>
    public void Adopt(ExploredMapData saved)
    {
        _map = saved;
        _savedComing = false;
        _ = _stale.RemoveWhere(key => !saved.Chunks.ContainsKey(key));
    }

    /// <summary>Marks an explored chunk as needing re-capture (e.g. a structure was built or demolished).</summary>
    public void Invalidate(int chunkX, int chunkY)
    {
        long key = Chunk2D.PackKey(chunkX, chunkY);
        // While the saved map is still being read, every chunk may be in it.
        if (_savedComing || _map.Chunks.ContainsKey(key))
        {
            _ = _stale.Add(key);
        }
    }

    /// <summary>Attempts to read an explored chunk snapshot by chunk coordinates.</summary>
    public bool TryGetSnapshot(int chunkX, int chunkY, out ExploredChunkSnapshot? snapshot) =>
        _map.Chunks.TryGetValue(Chunk2D.PackKey(chunkX, chunkY), out snapshot);

    /// <summary>Returns whether chunk <c>(chunkX, chunkY)</c> has been explored.</summary>
    public bool IsExplored(int chunkX, int chunkY) => _map.Chunks.ContainsKey(Chunk2D.PackKey(chunkX, chunkY));

    /// <summary>Returns which of the eight chunks around <c>(chunkX, chunkY)</c> are explored.</summary>
    public ExploredNeighbours ExploredAround(int chunkX, int chunkY)
    {
        ExploredNeighbours explored = ExploredNeighbours.None;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dy != 0) && this.IsExplored(chunkX + dx, chunkY + dy))
                {
                    explored |= ExploredNeighbourOrder.At(dx, dy);
                }
            }
        }

        return explored;
    }

    /// <summary>Returns the biome of an already-explored tile, if available.</summary>
    public bool TryGetBiome(int tileX, int tileY, out BiomeKind biome)
    {
        if (this.TryGetSnapshot(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ExploredChunkSnapshot? snapshot))
        {
            biome = (BiomeKind)snapshot!.Biomes[(Chunk2D.ToLocalCoord(tileY) * Chunk2D.Size) + Chunk2D.ToLocalCoord(tileX)];
            return true;
        }

        biome = default;
        return false;
    }

    /// <summary>
    /// Captures loaded terrain chunks within <paramref name="exploreRadiusChunks"/> of the player (steady-state calls
    /// inside already-explored chunks perform zero allocations).
    /// </summary>
    public void Record(
        ChunkWorld2D world,
        IVectorArtLibrary? art,
        Vector2 playerWorldPos,
        int exploreRadiusChunks,
        int maxChunksToBake)
    {
        float tileSize = MathF.Max(1f, world.TileSize);
        int centerCx = Chunk2D.ToChunkCoord((int)MathF.Floor(playerWorldPos.X / tileSize));
        int centerCy = Chunk2D.ToChunkCoord((int)MathF.Floor(playerWorldPos.Y / tileSize));

        if (centerCx == _lastCaptureChunkX && centerCy == _lastCaptureChunkY && _stale.Count == 0)
        {
            return;
        }

        bool capturedAny = false;
        bool allCompleted = true;
        int bakedThisCall = 0;
        for (int cy = centerCy - exploreRadiusChunks; cy <= centerCy + exploreRadiusChunks; cy++)
        {
            for (int cx = centerCx - exploreRadiusChunks; cx <= centerCx + exploreRadiusChunks; cx++)
            {
                long key = Chunk2D.PackKey(cx, cy);
                bool needRebake = _stale.Contains(key);
                if (_map.Chunks.TryGetValue(key, out ExploredChunkSnapshot? existing) && !needRebake)
                {
                    continue;
                }

                if (bakedThisCall >= maxChunksToBake)
                {
                    allCompleted = false;
                    continue;
                }

                // A bake reads the neighbours' edge tiles, and the outer ring streams in over several frames.
                if (!world.Chunks.TryGet(cx, cy, out Chunk2D? chunk) || chunk is null || ChunkSides.LoadedAround(world, cx, cy) != LoadedSides.All)
                {
                    allCompleted = false;
                    continue;
                }

                if (needRebake)
                {
                    _ = _stale.Remove(key);
                }

                byte[] pixels = new byte[ExploredChunkSnapshot.PixelByteCount];
                byte[] biomes = new byte[ExploredChunkSnapshot.BiomeByteCount];
                ChunkBaker.Bake(chunk, world, art, pixels, biomes);
                _map.Chunks[key] = new ExploredChunkSnapshot(cx, cy, pixels, biomes) { BakeVersion = (existing?.BakeVersion ?? 0) + 1 };

                this.RecordLandmarks(chunk, world);
                capturedAny = true;
                bakedThisCall++;
            }
        }

        if (allCompleted && _stale.Count == 0)
        {
            _lastCaptureChunkX = centerCx;
            _lastCaptureChunkY = centerCy;
        }

        if (capturedAny)
        {
            _changes.Explored();
        }
    }

    private void RecordLandmarks(Chunk2D chunk, ChunkWorld2D world)
    {
        for (int i = 0; i < chunk.PointsOfInterest.Count; i++)
        {
            PointOfInterest poi = chunk.PointsOfInterest[i];
            if (Chunk2D.ToChunkCoord(poi.TileX) != chunk.ChunkX || Chunk2D.ToChunkCoord(poi.TileY) != chunk.ChunkY)
            {
                continue;
            }

            MapLandmarkKind kind = MapLandmarkMapper.FromPointOfInterest(poi.Type);
            if (kind.IsLasting())
            {
                _ = _map.AddPoi(poi.TileX, poi.TileY, kind);
            }
        }

        this.RecordBalloon(chunk, world);
        this.RecordOutpost(chunk, world);
        this.RecordPlaces(chunk, world);
        this.RecordDeepWay(chunk, world);

        MapLandmarkKind caveKind = MapLandmarkMapper.FromCavePortal(world.Generator.CavePortalKind);
        if (caveKind != MapLandmarkKind.None && world.Generator.Caves is { } caves)
        {
            (int cellX, int cellY) = CaveEntranceResolver.CellOfChunk(chunk.ChunkX, chunk.ChunkY);
            CaveEntranceSite site = caves.GetCell(cellX, cellY);
            if (site.Exists && Chunk2D.ToChunkCoord(site.TileX) == chunk.ChunkX && Chunk2D.ToChunkCoord(site.TileY) == chunk.ChunkY)
            {
                _ = _map.AddPoi(site.TileX, site.TileY, caveKind);
            }
        }
    }

    // The one way of a cell between a mine and the underworld: the shaft from above, the ascent from below (ADR-227).
    private void RecordDeepWay(Chunk2D chunk, ChunkWorld2D world)
    {
        if (world.Generator is not IDeepShaftSites ways)
        {
            return;
        }

        (int cellX, int cellY) = CaveEntranceResolver.CellOfChunk(chunk.ChunkX, chunk.ChunkY);
        if (ways.TryGetDeepShaft(cellX, cellY, out (int TileX, int TileY) tile) &&
            Chunk2D.ToChunkCoord(tile.TileX) == chunk.ChunkX && Chunk2D.ToChunkCoord(tile.TileY) == chunk.ChunkY)
        {
            MapLandmarkKind kind = world.Generator.CavePortalKind == StructureKind.DeepAscent
                ? MapLandmarkKind.DeepAscent
                : MapLandmarkKind.DeepShaft;
            _ = _map.AddPoi(tile.TileX, tile.TileY, kind);
        }
    }

    private void RecordOutpost(Chunk2D chunk, ChunkWorld2D world)
    {
        if (world.Generator is not IOutpostSites { Outposts: { } outposts })
        {
            return;
        }

        (int cellX, int cellY) = OutpostResolver.Grid.CellOfTile(chunk.ChunkX * Chunk2D.Size, chunk.ChunkY * Chunk2D.Size);
        if (!outposts.TryPeekCell(cellX, cellY, out OutpostSite site) ||
            Chunk2D.ToChunkCoord(site.TileX) != chunk.ChunkX || Chunk2D.ToChunkCoord(site.TileY) != chunk.ChunkY)
        {
            return;
        }

        long key = Chunk2D.PackKey(site.TileX, site.TileY);
        bool stands = world.Buildings.TryGetStructure(site.TileX, site.TileY, out StructureTile banner) &&
            banner.Type == StructureKind.WarBanner;
        if (world.HasFallen(site.TileX, site.TileY) || (!stands && _banners.Contains(key)))
        {
            _ = _map.AddPoi(site.TileX, site.TileY, MapLandmarkKind.OutpostFreed);
        }
        else if (stands)
        {
            _ = _banners.Add(key);
            _ = _map.AddPoi(site.TileX, site.TileY, MapLandmarkKind.OutpostHeld);
        }
    }

    // Every kind of lone place that has a mark is marked the same way, once the chunk it stands in is seen.
    private void RecordPlaces(Chunk2D chunk, ChunkWorld2D world)
    {
        if (world.Generator is not IPlaceWorld { Places: { } places })
        {
            return;
        }

        for (int i = 0; i < places.Count; i++)
        {
            PlaceSites sites = places[i];
            (int cellX, int cellY) = sites.Grid.CellOfTile(chunk.ChunkX * Chunk2D.Size, chunk.ChunkY * Chunk2D.Size);
            if (sites.TryPeekCell(cellX, cellY, out PlaceSite site) &&
                Chunk2D.ToChunkCoord(site.TileX) == chunk.ChunkX && Chunk2D.ToChunkCoord(site.TileY) == chunk.ChunkY)
            {
                MapLandmarkKind mark = MapLandmarkMapper.FromPlace(sites.Kind);
                if (mark != MapLandmarkKind.None)
                {
                    _ = _map.AddPoi(site.TileX, site.TileY, mark);
                }
            }
        }
    }

    private void RecordBalloon(Chunk2D chunk, ChunkWorld2D world)
    {
        if (world.Generator is not IWildBalloonSites { Balloons: { } balloons })
        {
            return;
        }

        int x = chunk.ChunkX * Chunk2D.Size;
        int y = chunk.ChunkY * Chunk2D.Size;
        if (balloons.TryPeekSiteIn(x, y, x + Chunk2D.Size - 1, y + Chunk2D.Size - 1, out WildBalloonSite site))
        {
            _ = _map.AddPoi(site.TileX, site.TileY, MapLandmarkKind.Balloon);
        }
    }
}
