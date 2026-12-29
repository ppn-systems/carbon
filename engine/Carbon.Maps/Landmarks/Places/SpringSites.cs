// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology.Rivers;
using Carbon.Maps.Settlements;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// The hot springs (ADR-213): pools in frozen tundra and on alpine peaks, on level dry ground one can walk away from,
/// clear of villages, inns, lighthouses and everything else that is placed.
/// </summary>
public sealed class SpringSites : PlaceSites
{
    /// <summary>Edge of a spring's cell in tiles.</summary>
    public const int Cell = 700;

    /// <summary>The least distance from a village's footprint in tiles.</summary>
    public const int VillageClearance = 150;

    /// <summary>The least distance from the first spawn in tiles.</summary>
    public const int SpawnClearance = 200;

    /// <summary>The least distance from a shrine, a balloon, a cave's mouth, an outpost, an inn and a lighthouse in tiles.</summary>
    public const int SiteClearance = 48;

    private const int Margin = 80;
    private const int PadReach = 8;
    private const int SnowReach = 12;
    private const float RiverClearance = 14f;
    private const ulong Salt = 0x535052494E475321UL; // "SPRINGS!"

    private readonly ITileSource _tiles;
    private readonly FlatPadJudge _pad;
    private readonly IRiverDistanceSource _rivers;
    private readonly PlaceNeighbours _neighbours;
    private readonly PlaceSites _inns;
    private readonly PlaceSites _lighthouses;

    internal SpringSites(
        ulong seed, ITileSource tiles, IRiverDistanceSource rivers, PlaceNeighbours neighbours, PlaceSites inns, PlaceSites lighthouses)
        : base(seed, PlaceKind.HotSpring, Cell, Margin, SpringLayouts.Reach + 1, Salt)
    {
        _tiles = tiles;
        _pad = new FlatPadJudge(tiles, PadReach);
        _rivers = rivers;
        _neighbours = neighbours;
        _inns = inns;
        _lighthouses = lighthouses;
    }

    /// <summary>Gets the top-left tile of a site's pool.</summary>
    public static (int X, int Y) PoolTile(in PlaceSite site) => (site.TileX - SpringLayouts.StepX, site.TileY - SpringLayouts.StepY);

    /// <inheritdoc/>
    public override bool Covers(in PlaceSite site, int tileX, int tileY)
    {
        if (!site.Exists)
        {
            return false;
        }

        (int left, int top) = PoolTile(in site);
        int x = tileX - left;
        int y = tileY - top;
        return x is >= SpringLayouts.ClearLeft and <= SpringLayouts.ClearRight &&
            y is >= SpringLayouts.ClearTop and <= SpringLayouts.ClearBottom;
    }

    /// <inheritdoc/>
    public override void Expand(in PlaceSite site, List<VillagePlacement> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        (int left, int top) = PoolTile(in site);
        SpringLayouts.Expand(left, top, site.Variant, output);
    }

    // The cheapest refusals first; the villages last, for they are the costliest to know.
    private protected override bool Fits(int tileX, int tileY, int pass) =>
        _neighbours.IsFarFromSpawn(tileX, tileY, SpawnClearance) &&
        this.IsSnow(tileX, tileY) && this.LiesInSnow(tileX, tileY) &&
        _pad.Fits(tileX, tileY) &&
        _rivers.GetDistance(tileX, tileY) >= RiverClearance &&
        _neighbours.IsClearOfSites(tileX, tileY, SiteClearance) &&
        !_inns.IsWithin(tileX, tileY, SiteClearance) &&
        !_lighthouses.IsWithin(tileX, tileY, SiteClearance) &&
        _neighbours.IsClearOfVillages(tileX, tileY, VillageClearance);

    private bool IsSnow(int tileX, int tileY) =>
        _tiles.SampleTile(tileX, tileY).Biome is BiomeKind.FrozenTundra or BiomeKind.AlpinePeaks;

    // A pool in the snow, not at its edge: the eight ways from it are snow still a screen away.
    private bool LiesInSnow(int tileX, int tileY)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dy != 0) && !this.IsSnow(tileX + (dx * SnowReach), tileY + (dy * SnowReach)))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
