// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Maps.Worlds;

/// <summary>
/// Loaded hand-crafted 2D tilemap containing O(1) terrain lookup, layered floors/structures,
/// chunk-indexed props, and NPC placements (ADR-050).
/// </summary>
public sealed class HandCraftedMapTemplate
{
    private static readonly MapTile s_defaultSkyTile =
        new(BiomeKind.SkyAbyss, 0.0f, 0.45f, 0.50f, IsSolid: true, Variant: 0, HeightLevel: 0);

    private readonly MapTile[] _tiles;
    private readonly Dictionary<long, List<HandCraftedPropPlacement>> _propsByChunk;

    internal HandCraftedMapTemplate(
        string mapId,
        int originX,
        int originY,
        int width,
        int height,
        (int X, int Y) spawnTile,
        (int X, int Y) balloonDockTile,
        MapTile[] tiles,
        List<HandCraftedStructurePlacement> structures,
        Dictionary<long, List<HandCraftedPropPlacement>> propsByChunk,
        List<HandCraftedNpcPlacement> npcs)
    {
        this.MapId = mapId;
        this.OriginX = originX;
        this.OriginY = originY;
        this.Width = width;
        this.Height = height;
        this.SpawnTile = spawnTile;
        this.BalloonDockTile = balloonDockTile;
        _tiles = tiles;
        this.Structures = structures;
        _propsByChunk = propsByChunk;
        this.Npcs = npcs;
    }

    /// <summary>Identifier of this map (e.g. <c>"skyhaven"</c>).</summary>
    public string MapId { get; }

    /// <summary>World tile X of grid column 0.</summary>
    public int OriginX { get; }

    /// <summary>World tile Y of grid row 0.</summary>
    public int OriginY { get; }

    /// <summary>Map width in tiles.</summary>
    public int Width { get; }

    /// <summary>Map height in tiles.</summary>
    public int Height { get; }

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
    public MapTile SampleTile(int worldX, int worldY)
    {
        int lx = worldX - this.OriginX;
        int ly = worldY - this.OriginY;
        if ((uint)lx >= (uint)this.Width || (uint)ly >= (uint)this.Height)
        {
            return s_defaultSkyTile with { Variant = ComputeTileVariant(worldX, worldY) };
        }

        return _tiles[(ly * this.Width) + lx];
    }

    /// <summary>Returns the pre-indexed props belonging to chunk <c>(chunkX, chunkY)</c>.</summary>
    public ReadOnlySpan<HandCraftedPropPlacement> GetPropsInChunk(int chunkX, int chunkY)
    {
        long key = Chunk2D.PackKey(chunkX, chunkY);
        return _propsByChunk.TryGetValue(key, out List<HandCraftedPropPlacement>? list)
            ? CollectionsMarshal.AsSpan(list)
            : ReadOnlySpan<HandCraftedPropPlacement>.Empty;
    }
}
