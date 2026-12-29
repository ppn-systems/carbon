// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology.Rivers;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// The wayfarer inns (ADR-212): alone in volcanic ashland, on alpine peaks and in the red mesa, on level dry ground one
/// can walk away from, far from every village and clear of what else is placed.
/// </summary>
public sealed class InnSites : PlaceSites
{
    /// <summary>Edge of an inn's cell in tiles.</summary>
    public const int Cell = 800;

    /// <summary>The least distance from a village's footprint in tiles.</summary>
    public const int VillageClearance = 250;

    /// <summary>The least distance from the first spawn in tiles.</summary>
    public const int SpawnClearance = 250;

    /// <summary>The least distance from a shrine, a balloon, a cave's mouth and an outpost in tiles.</summary>
    public const int SiteClearance = 48;

    private const int Margin = 100;
    private const int PadReach = 8;
    private const float RiverClearance = 14f;
    private const ulong Salt = 0x494E4E5349544553UL; // "INNSITES"

    private readonly ITileSource _tiles;
    private readonly FlatPadJudge _pad;
    private readonly IRiverDistanceSource _rivers;
    private readonly PlaceNeighbours _neighbours;
    private readonly StructureCatalog _structures;
    private readonly Lazy<VillageBuildingCatalog> _styles;

    internal InnSites(
        ulong seed,
        ITileSource tiles,
        IRiverDistanceSource rivers,
        PlaceNeighbours neighbours,
        StructureCatalog structures)
        : base(seed, PlaceKind.Inn, Cell, Margin, PadReach, Salt)
    {
        _tiles = tiles;
        _pad = new FlatPadJudge(tiles, PadReach);
        _rivers = rivers;
        _neighbours = neighbours;
        _structures = structures;
        _styles = new(() => VillageBuildingCatalog.LoadEmbedded(structures));
    }

    /// <summary>Gets the tile the innkeeper of a site stands on.</summary>
    public (int X, int Y) KeeperTile(in PlaceSite site)
    {
        _ = VillageBlueprint.TryGetNpcTile(this.PlotOf(in site), out int x, out int y);
        return (x, y);
    }

    /// <inheritdoc/>
    public override bool Covers(in PlaceSite site, int tileX, int tileY)
    {
        if (!site.Exists)
        {
            return false;
        }

        // The house, its yard and one tile round them.
        int x = tileX - (site.TileX - InnLayouts.DoorX);
        int y = tileY - (site.TileY - InnLayouts.DoorstepY);
        return x >= -1 && x <= InnLayouts.Width && y >= -1 && y <= InnLayouts.Height;
    }

    /// <inheritdoc/>
    public override void Expand(in PlaceSite site, List<VillagePlacement> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        VillageBlueprint.Expand(_styles.Value, _structures, this.PlotOf(in site), output);
    }

    // Ashland is the smallest of the three lands: a cell that has some gives it the inn.
    private protected override int Passes => 2;

    // The cheapest refusals first; the villages last, for they are the costliest to know.
    private protected override bool Fits(int tileX, int tileY, int pass) =>
        _neighbours.IsFarFromSpawn(tileX, tileY, SpawnClearance) &&
        IsInnLand(_tiles.SampleTile(tileX, tileY).Biome, pass) &&
        _pad.Fits(tileX, tileY) &&
        _rivers.GetDistance(tileX, tileY) >= RiverClearance &&
        _neighbours.IsClearOfSites(tileX, tileY, SiteClearance) &&
        _neighbours.IsClearOfVillages(tileX, tileY, VillageClearance);

    private static bool IsInnLand(BiomeKind biome, int pass) => pass == 0
        ? biome is BiomeKind.VolcanicAshland
        : biome is BiomeKind.AlpinePeaks or BiomeKind.RedMesa;

    // A house of the desert villages in the mesa, of the snow villages elsewhere: stone walls about a wooden floor.
    private VillagePlot PlotOf(in PlaceSite site)
    {
        VillageStyle style = _tiles.SampleTile(site.TileX, site.TileY).Biome == BiomeKind.RedMesa ? VillageStyle.Desert : VillageStyle.Snow;
        return new VillagePlot(
            InnLayouts.Of(site.Variant), VillageBuildingRole.House, style, site.TileX - InnLayouts.DoorX, site.TileY - InnLayouts.DoorstepY,
            0, InnLayouts.Width, (byte)InnLayouts.Height);
    }
}
