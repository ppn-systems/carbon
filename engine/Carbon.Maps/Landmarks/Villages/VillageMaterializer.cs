// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Settlements;
using Carbon.Maps.Settlements.Buildings;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Math;

namespace Carbon.Maps.Landmarks.Villages;

/// <summary>
/// Puts the buildings and paved streets of a village's plan on the world's building grid as real structures owned by
/// <see cref="StructureOwners.Village"/> (ADR-025). Every placement goes through <see cref="BuildingGrid.PlaceStructure"/>
/// and <see cref="Building.Construction.RecordBook"/>, so the structures are written to chunk deltas, persisted and replicated exactly
/// like player builds. Idempotent: tiles that already hold a structure or a construction site are left alone, so running
/// it again (after a restart, or for every chunk of the village) changes nothing. Server only; not thread-safe (world lock).
/// </summary>
public sealed class VillageMaterializer
{
    // What a village builds besides its style's palette: the masonry some roles and every yard use, and its furniture.
    private static readonly StructureKind[] s_beyondPalette =
    [
        StructureKind.StoneWall, StructureKind.StoneDoor, StructureKind.StoneFloor, StructureKind.PlankDeck,
        StructureKind.RoofPillar, StructureKind.ForgeAnvil, StructureKind.Workbench, StructureKind.Stove,
        StructureKind.WoodShelf, StructureKind.WoodTable, StructureKind.WoodBed, StructureKind.WoodChest,
        StructureKind.MarketStall, StructureKind.BountyBoard, StructureKind.Campfire, StructureKind.VillageSign,
    ];

    private readonly ChunkWorld2D _world;
    private readonly VillageBuildingCatalog _villages;
    private readonly StructureCatalog _structures;
    private readonly List<VillagePlacement> _scratch = new(512);

    /// <summary>Initializes a new instance of the <see cref="VillageMaterializer"/> class.</summary>
    /// <param name="world">The world to build in.</param>
    /// <param name="villages">Village templates.</param>
    /// <param name="structures">Structure definitions.</param>
    public VillageMaterializer(ChunkWorld2D world, VillageBuildingCatalog villages, StructureCatalog structures)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _villages = villages ?? throw new ArgumentNullException(nameof(villages));
        _structures = structures ?? throw new ArgumentNullException(nameof(structures));
    }

    /// <summary>Refuses a structure catalog that lacks a kind some village builds.</summary>
    /// <param name="structures">Structure definitions.</param>
    /// <param name="villages">Village style palettes.</param>
    /// <exception cref="InvalidDataException">A kind is missing.</exception>
    public static void RequireKinds(StructureCatalog structures, VillageBuildingCatalog villages)
    {
        ArgumentNullException.ThrowIfNull(structures);
        ArgumentNullException.ThrowIfNull(villages);
        foreach (StructureKind kind in s_beyondPalette)
        {
            Require(structures, kind);
        }

        foreach (VillageStyle style in Enum.GetValues<VillageStyle>())
        {
            VillageStylePalette palette = villages.Palette(style);
            Require(structures, palette.Wall);
            Require(structures, palette.Door);
            Require(structures, palette.Floor);
            if (palette.Porch != StructureKind.None)
            {
                Require(structures, palette.Porch);
            }
        }
    }

    private static void Require(StructureCatalog structures, StructureKind kind)
    {
        if (!structures.TryGet(kind, out _))
        {
            throw new InvalidDataException($"structures.json is missing {kind}, which villages build.");
        }
    }

    /// <summary>Gets the site (<see cref="PointOfInterestResolver.SiteSize"/> tiles) that owns a chunk.</summary>
    public static (int SiteX, int SiteY) SiteOfChunk(int chunkX, int chunkY) =>
        (DeterministicMath.FloorDiv(chunkX * Chunk2D.Size, PointOfInterestResolver.SiteSize), DeterministicMath.FloorDiv(chunkY * Chunk2D.Size, PointOfInterestResolver.SiteSize));

    /// <summary>Gets the village plots of a site (empty when the site holds no village).</summary>
    public ReadOnlySpan<VillagePlot> PlotsOf(int siteX, int siteY) =>
        _world.Generator.Landmarks is { } landmarks
            ? landmarks.GetLayout(siteX, siteY).Plots
            : ReadOnlySpan<VillagePlot>.Empty;

    /// <summary>
    /// Builds every missing structure of the site's village.
    /// </summary>
    /// <param name="siteX">Site X.</param>
    /// <param name="siteY">Site Y.</param>
    /// <param name="touchedChunks">Receives the packed keys of chunks that changed (optional).</param>
    /// <param name="onChestPlaced">Invoked for each newly placed <see cref="StructureKind.WoodChest"/> (<c>tileX</c>, <c>tileY</c>, role).</param>
    /// <returns>Number of structure tiles placed.</returns>
    public int Materialize(int siteX, int siteY, ISet<long>? touchedChunks = null, Action<int, int, VillageBuildingRole>? onChestPlaced = null)
    {
        if (_world.Generator.Landmarks is not { } landmarks)
        {
            return 0;
        }

        LandmarkLayout layout = landmarks.GetLayout(siteX, siteY);
        ReadOnlySpan<VillagePlot> plots = layout.Plots;
        int placed = 0;
        for (int i = 0; i < plots.Length; i++)
        {
            _scratch.Clear();
            VillageBlueprint.Expand(_villages, _structures, plots[i], _scratch);

            // Walls and doors first so autotiling sees whole outlines, then floors, then furniture over them.
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (VillagePlacement p in _scratch)
                {
                    bool furniture = p.FloorBeneath != StructureKind.None || this.IsFurnitureType(p.Type);
                    if (pass == 0 == furniture)
                    {
                        continue;
                    }

                    if (this.TryPlace(p))
                    {
                        placed++;
                        _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(p.X), Chunk2D.ToChunkCoord(p.Y)));
                        if (p.Type == StructureKind.WoodChest)
                        {
                            onChestPlaced?.Invoke(p.X, p.Y, plots[i].Role);
                        }
                    }
                }
            }
        }

        // The square, the streets and the door paths, paved with the village's floor (ADR-027 revision 3).
        if (plots.Length > 0)
        {
            StructureKind paving = VillageBlueprint.PavingType(_villages, plots[0].Style);
            foreach ((int x, int y) in layout.PavedTiles)
            {
                if (this.TryPlace(new VillagePlacement(x, y, paving, StructureRotation.North, x, y, StructureKind.None)))
                {
                    placed++;
                    _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)));
                }
            }
        }

        foreach ((int x, int y) in layout.Signs)
        {
            if (this.TryPlace(new VillagePlacement(x, y, StructureKind.VillageSign, StructureRotation.North, x, y, StructureKind.None)))
            {
                placed++;
                _ = touchedChunks?.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)));
            }
        }

        return placed;
    }

    private bool IsFurnitureType(StructureKind type) =>
        _structures.TryGet(type, out StructureDefinition definition) &&
        definition.CreateTile().Category is StructureCategory.Furniture or StructureCategory.Station;

    private bool TryPlace(in VillagePlacement p) => TryPlace(_world, _structures, in p, StructureOwners.Village);

    /// <summary>Puts one piece on a tile nothing stands on, recorded for <paramref name="ownerId"/>.</summary>
    internal static bool TryPlace(ChunkWorld2D world, StructureCatalog structures, in VillagePlacement p, ulong ownerId)
    {
        if (world.Buildings.TryGetStructure(p.X, p.Y, out StructureTile existing) && existing.IsOccupied)
        {
            return false;
        }

        if (world.SiteBook.IsReserved(p.X, p.Y))
        {
            return false;
        }

        if (!structures.TryGet(p.Type, out StructureDefinition definition))
        {
            return false;
        }

        StructureTile tile = definition.CreateTile();
        if (!tile.IsOccupied)
        {
            return false;
        }

        world.Buildings.PlaceStructure(p.X, p.Y, in tile);
        world.Records.SetRecord(p.X, p.Y, new StructureRecord(
            ownerId,
            (byte)(p.X - p.AnchorX),
            (byte)(p.Y - p.AnchorY),
            p.Rotation,
            p.FloorBeneath));
        return true;
    }
}
