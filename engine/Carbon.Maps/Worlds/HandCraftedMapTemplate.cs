// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Maps.Data;

namespace Carbon.Maps.Worlds;

/// <summary>
/// Loaded hand-crafted 2D tilemap containing O(1) terrain lookup, layered floors/structures,
/// chunk-indexed props, and NPC placements (ADR-050).
/// </summary>
public sealed class HandCraftedMapTemplate
{
    private readonly HandCraftedTerrain _terrain;
    private readonly Dictionary<long, List<HandCraftedPropPlacement>> _propsByChunk;

    internal HandCraftedMapTemplate(
        string mapId,
        HandCraftedTerrain terrain,
        (int X, int Y) spawnTile,
        (int X, int Y) balloonDockTile,
        List<HandCraftedStructurePlacement> structures,
        Dictionary<long, List<HandCraftedPropPlacement>> propsByChunk,
        List<HandCraftedNpcPlacement> npcs)
    {
        this.MapId = mapId;
        _terrain = terrain;
        this.SpawnTile = spawnTile;
        this.BalloonDockTile = balloonDockTile;
        this.Structures = structures;
        _propsByChunk = propsByChunk;
        this.Npcs = npcs;
    }

    /// <summary>Identifier of this map (e.g. <c>"skyhaven"</c>).</summary>
    public string MapId { get; }

    /// <summary>World tile X of grid column 0.</summary>
    public int OriginX => _terrain.Area.OriginX;

    /// <summary>World tile Y of grid row 0.</summary>
    public int OriginY => _terrain.Area.OriginY;

    /// <summary>Map width in tiles.</summary>
    public int Width => _terrain.Area.Width;

    /// <summary>Map height in tiles.</summary>
    public int Height => _terrain.Area.Height;

    /// <summary>Default player arrival tile.</summary>
    public (int X, int Y) SpawnTile { get; }

    /// <summary>Primary Airship Balloon dock tile.</summary>
    public (int X, int Y) BalloonDockTile { get; }

    /// <summary>Gets the tile of the guild chest (ADR-085 D4); null when the map names none.</summary>
    public (int X, int Y)? GuildVaultTile { get; init; }

    /// <summary>Ordered floor and structure placements for this map.</summary>
    public IReadOnlyList<HandCraftedStructurePlacement> Structures { get; }

    /// <summary>Static NPC placements for this map.</summary>
    public IReadOnlyList<HandCraftedNpcPlacement> Npcs { get; }

    /// <summary>Computes the deterministic visual variant byte for a tile coordinate.</summary>
    public static byte ComputeTileVariant(int worldX, int worldY) =>
        (byte)(((uint)(worldX * 73856093) ^ (uint)(worldY * 19349663)) & 0xFF);

    /// <summary>Samples the terrain tile at <paramref name="worldX"/>, <paramref name="worldY"/> in O(1).</summary>
    public MapTile SampleTile(int worldX, int worldY) => _terrain.SampleTile(worldX, worldY);

    /// <summary>Returns the pre-indexed props belonging to chunk <c>(chunkX, chunkY)</c>.</summary>
    public ReadOnlySpan<HandCraftedPropPlacement> GetPropsInChunk(int chunkX, int chunkY)
    {
        long key = Chunk2D.PackKey(chunkX, chunkY);
        return _propsByChunk.TryGetValue(key, out List<HandCraftedPropPlacement>? list)
            ? CollectionsMarshal.AsSpan(list)
            : ReadOnlySpan<HandCraftedPropPlacement>.Empty;
    }
}
