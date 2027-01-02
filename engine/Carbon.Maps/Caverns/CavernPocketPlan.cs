// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Caverns.Kinds;
using Carbon.Maps.Caverns.Motherlodes;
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
    public const int TileCount = GridSize * GridSize;

    private readonly CaveEntranceSite _site;
    private readonly CavernPocketTiles _tiles;
    private readonly CavernPocketProps _props;
    private readonly (int TileX, int TileY)[] _caches;

    private CavernPocketPlan(
        CaveEntranceSite site,
        CavernPocketTiles tiles,
        CavernPocketProps props,
        GrandHallSites? hall,
        (int TileX, int TileY)[] caches,
        MotherlodeSite? motherlode,
        (int TileX, int TileY)? deepShaft,
        HiddenChamberSite? chamber)
    {
        this.DeepShaft = deepShaft;
        this.HiddenChamber = chamber;
        this.Motherlode = motherlode;
        _site = site;
        _tiles = tiles;
        _props = props;
        this.HasGrandHall = hall.HasValue;
        this.GrandHallBossTile = hall.GetValueOrDefault().BossTile;
        this.GrandHallChestTile = hall.GetValueOrDefault().ChestTile;
        _caches = caches;
    }

    public bool HasGrandHall { get; }

    public (int TileX, int TileY) GrandHallBossTile { get; }

    public (int TileX, int TileY) GrandHallChestTile { get; }

    /// <summary>Gets the world tiles of the miner's caches.</summary>
    public ReadOnlySpan<(int TileX, int TileY)> MinerCaches => _caches;

    /// <summary>Gets the motherlode of the mine, when it has one (ADR-194 D7).</summary>
    public MotherlodeSite? Motherlode { get; }

    /// <summary>Gets the world tile of the shaft that leads further down (ADR-227 D1).</summary>
    public (int TileX, int TileY)? DeepShaft { get; }

    /// <summary>Gets the side chamber behind a cracked wall, when the mine has one (ADR-228 D11).</summary>
    public HiddenChamberSite? HiddenChamber { get; }

    public bool OverlapsChunk(int baseTileX, int baseTileY) =>
        baseTileX + Chunk2D.Size > _site.TileX - HalfExtent &&
        baseTileX < _site.TileX + HalfExtent &&
        baseTileY + Chunk2D.Size > _site.TileY - HalfExtent &&
        baseTileY < _site.TileY + HalfExtent;

    public bool TrySampleTile(int worldTileX, int worldTileY, out MapTile tile)
    {
        int lx = worldTileX - _site.TileX + HalfExtent;
        int ly = worldTileY - _site.TileY + HalfExtent;
        if ((uint)lx >= GridSize || (uint)ly >= GridSize)
        {
            tile = default;
            return false;
        }

        tile = _tiles.At((ly * GridSize) + lx);
        return true;
    }

    public void CopyPropsForChunk(Chunk2D chunk, int chunkX, int chunkY) => _props.CopyTo(chunk, chunkX, chunkY);

    /// <summary>Makes the plan of the mine under <paramref name="site"/>.</summary>
    /// <param name="seed">World seed.</param>
    /// <param name="site">The entrance above it.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="mines">The kinds of mine.</param>
    /// <param name="clearShaftWay">
    /// <see langword="false"/> leaves what stands on the way to the shaft, for one who asks only where the shaft is.
    /// </param>
    public static CavernPocketPlan Build(
        ulong seed, in CaveEntranceSite site, float tileSize, MineCatalog mines, bool clearShaftWay = true)
    {
        ulong pocketSeed = SpatialHash.Hash(seed ^ 0xC47E9A1D5F0B3E21UL, site.CellX, site.CellY);
        FractalNoise2D floorNoise = new(pocketSeed ^ 0xBF58476D1CE4E5B9UL);

        CavernLayout layout = CavernLayout.Draw(pocketSeed);
        FractalNoise2D wallNoise = new(pocketSeed ^ 0x9E3779B97F4A7C15UL);
        using CavernFloor floor = new();
        CavernCarver.Carve(floor, layout, wallNoise);
        CavernWalls.Finish(floor);
        CavernHeights.Set(floor, floorNoise);
        GrandHallSites? hall = GrandHallSites.TrySelect(layout, floor, in site, out GrandHallSites found) ? found : null;

        CavernWays ways = CavernWays.From(floor, (HalfExtent, HalfExtent + 1));
        (int X, int Y)? lode = null;
        MapPropKind ore = MapPropKind.None;
        CarvedPocket pocket = new(site, floor, layout);
        if (MotherlodeSelector.TrySelect(pocketSeed, in pocket, mines, ways, out (int X, int Y) at, out ore))
        {
            lode = at;
        }

        (int X, int Y)[] caches = MinerCacheSites.Select(pocketSeed, layout, floor, in site, hall, lode);
        List<CavernPropEntry> rawProps = new(192);
        CavernReservedSpots reserved = new(hall, caches, lode);
        CavernFurnishing.Furnish(seed: seed, pocketSeed: pocketSeed, in pocket, in reserved, tileSize, mines, rawProps);
        MotherlodeSite? motherlode = null;
        if (lode is (int X, int Y) mass)
        {
            int worldX = site.TileX + mass.X - HalfExtent;
            int worldY = site.TileY + mass.Y - HalfExtent;
            rawProps.Add(MotherlodeMass.Make(worldX, worldY, ore, tileSize));
            motherlode = new MotherlodeSite(
                worldX, worldY, ore, CavernPropLook.Of(ore).Secondary,
                ToWorld(in site, MotherlodeSurroundings.Seam(floor, ways, mass)),
                ToWorld(in site, MotherlodeSurroundings.MouthsOf(floor, mass)));
        }

        // From a stream of its own, so that nothing else of the mine moves.
        List<(int X, int Y)> places = PlacesOf(in site, hall, caches, lode);
        (int TileX, int TileY)? deepShaft = null;
        if (DeepShaftPlace.TryChoose(seed, in site, floor, in reserved, out (int X, int Y) shaft))
        {
            if (clearShaftWay)
            {
                _ = DeepShaftWay.Clear(floor, mines, in site, in reserved, tileSize, rawProps, shaft);
            }

            deepShaft = (site.TileX + shaft.X - HalfExtent, site.TileY + shaft.Y - HalfExtent);

            // No chamber is hidden where the shaft is.
            places.Add(shaft);
        }

        HiddenChamberSite? chamber = Hide(pocketSeed, floor, in site, mines, places, tileSize, rawProps);

        // The tiles are taken last: the chamber is the last thing carved.
        CavernPocketTiles tiles = CavernPocketTiles.From(seed, in site, floor, floorNoise);
        CavernPocketProps props = CavernPocketProps.Bucket(in site, rawProps);

        return new CavernPocketPlan(
            site,
            tiles,
            props,
            hall,
            ToWorld(in site, caches),
            motherlode,
            deepShaft,
            chamber);
    }

    // What a hidden chamber keeps away from: the caches, the motherlode, the warden and his chest.
    private static List<(int X, int Y)> PlacesOf(
        in CaveEntranceSite site, GrandHallSites? hall, (int X, int Y)[] caches, (int X, int Y)? lode)
    {
        List<(int X, int Y)> places = [.. caches];
        if (lode is { } mass)
        {
            places.Add(mass);
        }

        if (hall is GrandHallSites sites)
        {
            places.Add((sites.BossTile.TileX - site.TileX + HalfExtent, sites.BossTile.TileY - site.TileY + HalfExtent));
            places.Add((sites.ChestTile.TileX - site.TileX + HalfExtent, sites.ChestTile.TileY - site.TileY + HalfExtent));
        }

        return places;
    }

    // Carves and fills the side chamber of a mine that has one, after every other place is set.
    private static HiddenChamberSite? Hide(
        ulong pocketSeed,
        CavernFloor floor,
        in CaveEntranceSite site,
        MineCatalog mines,
        List<(int X, int Y)> places,
        float tileSize,
        List<CavernPropEntry> props)
    {
        MineOreTable ores = mines[mines.KindOf(site.SurfaceBiome)].OresAt(site.ZoneTier);
        HashSet<(int X, int Y)> solid = [];
        foreach (CavernPropEntry entry in props)
        {
            if (entry.Prop.IsSolid)
            {
                _ = solid.Add((
                    TileSpace.TileOf(entry.Prop.WorldPositionX, tileSize) - site.TileX + HalfExtent,
                    TileSpace.TileOf(entry.Prop.WorldPositionY, tileSize) - site.TileY + HalfExtent));
            }
        }

        return HiddenChamberCarver.TryCarve(
            pocketSeed, floor, ores.ChamberChancePercent, CollectionsMarshal.AsSpan(places), solid, out CarvedHiddenChamber carved)
            ? HiddenChamberFilling.Fill(pocketSeed, in carved, in site, ores, mines.ChamberCacheChancePercent, tileSize, props)
            : null;
    }

    private static (int TileX, int TileY)[] ToWorld(in CaveEntranceSite site, (int X, int Y)[] caches)
    {
        (int TileX, int TileY)[] world = new (int TileX, int TileY)[caches.Length];
        for (int i = 0; i < caches.Length; i++)
        {
            world[i] = (site.TileX + caches[i].X - HalfExtent, site.TileY + caches[i].Y - HalfExtent);
        }

        return world;
    }
}
