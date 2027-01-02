// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Noise;

namespace Carbon.Maps.Underworld;

/// <summary>
/// The ground of the underworld as a function of seed and tile, and of the small record of the tile's cell (ADR-227 D5).
/// The ways and the landings come first, so nothing noise shapes can close them. Reading a tile of a known cell allocates
/// nothing.
/// </summary>
internal sealed class UnderworldGround
{
    /// <summary>The floor round each hub that is level, dry and empty, in tiles each way.</summary>
    public const int LandingTiles = 5;

    /// <summary>Half the least width of a way, in tiles.</summary>
    public const float WayHalfWidth = 3f;

    private const float WayRagged = 2.5f;
    private const float RaggedFrequency = 0.09f;
    private const float RockFrequency = 0.045f;
    private const float TerraceFrequency = 0.06f;
    private const float TerraceLine = 0.63f;
    private const ulong Salt = 0xD84C1A6F3B95E027UL;

    private readonly UnderworldCellResolver _cells;
    private readonly UnderworldLakes _lakes;
    private readonly FractalNoise2D _rock;
    private readonly FractalNoise2D _terrace;
    private readonly FractalNoise2D _ragged;

    public UnderworldGround(ulong seed, UnderworldCellResolver cells, UnderworldLairs lairs)
    {
        _cells = cells ?? throw new ArgumentNullException(nameof(cells));
        this.Regions = new UnderworldRegions(seed);
        _lakes = new UnderworldLakes(seed, this.Regions);
        _rock = new FractalNoise2D(seed ^ Salt);
        _terrace = new FractalNoise2D(seed ^ Salt ^ 0x9E3779B97F4A7C15UL);
        _ragged = new FractalNoise2D(seed ^ Salt ^ 0x94D049BB133111EBUL);
        this.GreatTemples = new GreatTempleSites(seed, lairs, cells);
        UnderworldRuinSites homes = new(seed, PlaceKind.LeftHome, cells, _lakes, this.Regions, this.GreatTemples);
        UnderworldRuinSites camps = new(seed, PlaceKind.MinersCamp, cells, _lakes, this.Regions, this.GreatTemples, homes);
        UnderworldRuinSites temples =
            new(seed, PlaceKind.RootTemple, cells, _lakes, this.Regions, this.GreatTemples, homes, camps);
        this.Ruins = [homes, camps, temples, this.GreatTemples];
    }

    /// <summary>Gets the ruins, whose yards are level bare floor.</summary>
    public UnderworldYardSites[] Ruins { get; }

    /// <summary>Gets the great temples round the lairs, which alone may stand on a way.</summary>
    public GreatTempleSites GreatTemples { get; }

    public UnderworldRegions Regions { get; }

    public UnderworldTile SampleTile(int tileX, int tileY) => this.SampleTile(tileX, tileY, out _);

    /// <summary>
    /// Samples a tile and says whether it lies on the floor round a hub or in a ruin's yard, which nothing grows on. The
    /// yards are asked once for both answers.
    /// </summary>
    public UnderworldTile SampleTile(int tileX, int tileY, out bool keptBare)
    {
        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile(tileX, tileY);
        UnderworldCell cell = _cells.GetCell(cellX, cellY);
        UnderworldRegion region = this.Regions.RegionAt(tileX, tileY, out float seaBorder);
        bool yard = this.IsYard(tileX, tileY);
        keptBare = yard || IsLanding(in cell, tileX, tileY);
        if (yard || this.IsOnWay(in cell, tileX, tileY))
        {
            return new UnderworldTile(region, UnderworldSoil.Way, 0);
        }

        if (_lakes.TryGet(tileX, tileY, region, seaBorder, out UnderworldSoil filling))
        {
            return new UnderworldTile(region, filling, 0);
        }

        if (_rock.Evaluate(tileX * RockFrequency, tileY * RockFrequency, octaves: 3) > RockLine(region))
        {
            return new UnderworldTile(region, UnderworldSoil.Rock, 2);
        }

        bool raised = _terrace.Evaluate(tileX * TerraceFrequency, tileY * TerraceFrequency, octaves: 2) > TerraceLine;
        return new UnderworldTile(region, UnderworldSoil.Floor, raised ? (byte)1 : (byte)0);
    }

    /// <summary>Whether a tile lies on the floor round a hub.</summary>
    public bool IsLanding(int tileX, int tileY)
    {
        (int cellX, int cellY) = CaveEntranceResolver.CellOfTile(tileX, tileY);
        UnderworldCell cell = _cells.GetCell(cellX, cellY);
        return IsLanding(in cell, tileX, tileY);
    }

    private bool IsYard(int tileX, int tileY)
    {
        foreach (UnderworldYardSites ruins in this.Ruins)
        {
            if (ruins.IsYard(tileX, tileY))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsLanding(in UnderworldCell cell, int tileX, int tileY) =>
        Math.Abs(tileX - cell.HubX) <= LandingTiles && Math.Abs(tileY - cell.HubY) <= LandingTiles;

    // The higher the line, the less rock: caps and shore are open, crystal stands thick.
    private static float RockLine(UnderworldRegion region) => region switch
    {
        UnderworldRegion.GlowcapForest => 0.60f,
        UnderworldRegion.SunlessShore => 0.66f,
        UnderworldRegion.CrystalForest => 0.55f,
        UnderworldRegion.SeaOfFire => 0.63f,
        _ => 0.60f,
    };

    private bool IsOnWay(in UnderworldCell cell, int tileX, int tileY)
    {
        if (IsLanding(in cell, tileX, tileY))
        {
            return true;
        }

        Vector2 place = new(tileX + 0.5f, tileY + 0.5f);
        if (!PassesAny(in cell, place, WayHalfWidth + WayRagged))
        {
            return false;
        }

        // The noise is read only beside a way, and only ever widens it.
        float widening = _ragged.Evaluate(tileX * RaggedFrequency, tileY * RaggedFrequency, octaves: 2);
        return PassesAny(in cell, place, WayHalfWidth + (WayRagged * widening));
    }

    /// <summary>Gets whether a place lies within <paramref name="reach"/> tiles of a way of the cell.</summary>
    internal static bool PassesAny(in UnderworldCell cell, Vector2 place, float reach)
    {
        foreach (UnderworldWay way in cell.Ways)
        {
            if (way.Passes(place, reach))
            {
                return true;
            }
        }

        return false;
    }
}
