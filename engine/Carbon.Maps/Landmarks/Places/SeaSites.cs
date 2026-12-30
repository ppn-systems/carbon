// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Settlements;

namespace Carbon.Maps.Landmarks.Places;

/// <summary>
/// The wrecks and the drowned temples (ADR-211 D1): in Deep water of the sea on every tile about them, far enough from
/// the abyss that no lair is near, and so far from every shore that nothing built on land can be in the way.
/// </summary>
public sealed class SeaSites : PlaceSites
{
    /// <summary>Edge of a wreck's cell in tiles.</summary>
    public const int WreckCell = 1200;

    /// <summary>Temples are the rarer of the two.</summary>
    public const int TempleCell = 1600;

    /// <summary>The least distance from the first spawn in tiles.</summary>
    public const int SpawnClearance = 200;

    /// <summary>The least distance between a wreck and a temple in tiles.</summary>
    public new const int SiteClearance = 96;

    /// <summary>How far about the anchor every tile is Deep water: farther than any guard is leashed to.</summary>
    public const int DeepRadius = 18;

    // The tiles the pieces and the chest of a place cover, from the anchor.
    private const int FootprintHalfWidth = 9;
    private const int FootprintNorth = 7;
    private const int FootprintSouth = 7;

    /// <summary>How far about the anchor no water is the abyss, where a lair could lie.</summary>
    public const int LairClearance = 32;

    private const int Margin = 64;
    private const ulong WreckSalt = 0x5348495057524B21UL; // "SHIPWRK!"
    private const ulong TempleSalt = 0x54454D504C452121UL; // "TEMPLE!!"

    // Tiles from the anchor to where the art ends on each side.
    private const int ArtLeft = -7;
    private const int ArtRight = 7;
    private const int ArtTop = -6;
    private const int ArtBottom = 5;

    private readonly ProceduralWorldGenerator _world;
    private readonly PlaceNeighbours _neighbours;
    private readonly PlaceSites? _others;

    internal SeaSites(ulong seed, ProceduralWorldGenerator world, PlaceKind kind, PlaceNeighbours neighbours, PlaceSites? others)
        : base(seed, kind, kind == PlaceKind.Shipwreck ? WreckCell : TempleCell, Margin, 4, kind == PlaceKind.Shipwreck ? WreckSalt : TempleSalt)
    {
        _world = world;
        _neighbours = neighbours;
        _others = others;
    }

    /// <summary>Gets the structure that stands for the whole of a place of this kind.</summary>
    public StructureKind AnchorKind => this.Kind == PlaceKind.Shipwreck ? StructureKind.Shipwreck : StructureKind.SunkenTemple;

    /// <summary>Gets the tile of a site's chest.</summary>
    public (int X, int Y) ChestTile(in PlaceSite site)
    {
        (int x, int y) = SeaPlacePlan.ChestOffset(this.Kind);
        return (site.TileX + x, site.TileY + y);
    }

    /// <inheritdoc/>
    public override bool Covers(in PlaceSite site, int tileX, int tileY) =>
        site.Exists &&
        tileX - site.TileX is >= ArtLeft and <= ArtRight &&
        tileY - site.TileY is >= ArtTop and <= ArtBottom;

    /// <inheritdoc/>
    public override void Expand(in PlaceSite site, List<VillagePlacement> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        (int x, int y) = this.ChestTile(in site);
        output.Add(Stand(site.TileX, site.TileY, this.AnchorKind));
        output.Add(Stand(x, y, StructureKind.SeaChest));
    }

    private static VillagePlacement Stand(int x, int y, StructureKind kind) =>
        new(x, y, kind, StructureRotation.North, x, y, StructureKind.None);

    // The sea is a part of every cell that has any, so few tiles are needed; a cell of land costs one noise sample each.
    private protected override int Candidates => 160;

    // Noise alone first, which builds no river region; the true water only for a tile that noise says is open sea.
    private protected override bool Fits(int tileX, int tileY, int pass) =>
        _neighbours.IsFarFromSpawn(tileX, tileY, SpawnClearance) &&
        this.LiesOffShore(tileX, tileY) &&
        this.IsDeepAbout(tileX, tileY) &&
        this.IsDeepUnder(tileX, tileY) &&
        this.IsNowhere(tileX, tileY, LairClearance, WaterDepthTier.Abyss) &&
        (_others is null || !_others.IsWithin(tileX, tileY, SiteClearance));

    private bool IsSea(int tileX, int tileY) => _world.SampleClimateBiome(tileX, tileY) == BiomeKind.ShallowWater &&
        _world.SampleClimateTile(tileX, tileY).Elevation < WorldConstants.SeaLevel;

    // The Deep band lies 40 to 120 tiles off a shore: no land within 48 tiles, and some within 112.
    private bool LiesOffShore(int tileX, int tileY)
    {
        if (!this.IsSea(tileX, tileY))
        {
            return false;
        }

        foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[(48, 0), (-48, 0), (0, 48), (0, -48), (34, 34), (-34, -34), (34, -34), (-34, 34)])
        {
            if (!this.IsSea(tileX + dx, tileY + dy))
            {
                return false;
            }
        }

        // Sixteen points 112 tiles out, as a table: the platform's sine may differ in the last bit (ADR-211).
        foreach ((int dx, int dy) in (ReadOnlySpan<(int, int)>)[
            (112, 0), (103, 42), (79, 79), (42, 103), (0, 112), (-42, 103), (-79, 79), (-103, 42),
            (-112, 0), (-103, -42), (-79, -79), (-42, -103), (0, -112), (42, -103), (79, -79), (103, -42)])
        {
            if (!this.IsSea(tileX + dx, tileY + dy))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsNowhere(int tileX, int tileY, int radius, WaterDepthTier tier)
    {
        for (int dy = -radius; dy <= radius; dy += 8)
        {
            for (int dx = -radius; dx <= radius; dx += 8)
            {
                if (WaterDepth.TierOf(_world.SampleTile(tileX + dx, tileY + dy)) == tier)
                {
                    return false;
                }
            }
        }

        return true;
    }

    // Every tile under the pieces and the chest, which the coarse look below steps over.
    private bool IsDeepUnder(int tileX, int tileY)
    {
        for (int dy = -FootprintNorth; dy <= FootprintSouth; dy++)
        {
            for (int dx = -FootprintHalfWidth; dx <= FootprintHalfWidth; dx++)
            {
                if (WaterDepth.TierOf(_world.SampleTile(tileX + dx, tileY + dy)) != WaterDepthTier.Deep)
                {
                    return false;
                }
            }
        }

        return true;
    }

    // Every other tile and the rim: the coast field is bilinear over sixteen tiles, so nothing shallower hides between.
    private bool IsDeepAbout(int tileX, int tileY)
    {
        for (int dy = -DeepRadius; dy <= DeepRadius; dy += 2)
        {
            for (int dx = -DeepRadius; dx <= DeepRadius; dx += 2)
            {
                if (WaterDepth.TierOf(_world.SampleTile(tileX + dx, tileY + dy)) != WaterDepthTier.Deep)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
