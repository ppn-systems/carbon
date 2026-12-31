// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Travel;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Ui.Skin;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Marks;

/// <summary>
/// The player's own waystones and bed on the World Map (ADR-152 D7), from the last waystone list the client holds. Nothing
/// is stored and nothing asked of the server; before the first list there are none.
/// </summary>
internal static class OwnPlaceMarks
{
    /// <summary>Adds a mark for each destination of this world, unless the server's state of its tile holds no such structure.</summary>
    public static void Add(MapMarkList list, IWorldTerrainView terrain, ITravelSession travel, float pixelsPerTile, float namedFrom,
        in WorldMapView view, in WorldMapPlot plot)
    {
        WaystoneDestinationView[]? entries = travel.Waystones.Entries;
        if (entries is null)
        {
            return;
        }

        for (int i = 0; i < entries.Length; i++)
        {
            WaystoneDestinationView entry = entries[i];
            bool bed = entry.Kind == WaystoneDestinationKind.HomeBed;
            if ((!bed && entry.Kind != WaystoneDestinationKind.Waystone) ||
                !string.Equals(entry.WorldId, terrain.WorldId, StringComparison.OrdinalIgnoreCase) ||
                IsGone(terrain, entry.TileX, entry.TileY, bed ? StructureKind.WoodBed : StructureKind.Waystone))
            {
                continue;
            }

            Vector2 at = view.Project(entry.TileX + 0.5f, entry.TileY + 0.5f);
            if (!plot.Contains(at, WorldMapMarkCollector.PlaceMargin))
            {
                continue;
            }

            list.Add(new MapMark(
                bed ? MapMarkKind.HomeBed : MapMarkKind.Waystone,
                MapMarkRank.OwnPlace,
                at,
                bed ? LandmarkGlyphs.HomeBedHalfSize(LandmarkGlyphs.WorldMapCell) : LandmarkGlyphs.WaystoneHalfSize(LandmarkGlyphs.WorldMapCell))
            {
                Name = !bed && pixelsPerTile >= namedFrom ? WaystoneDestinationNames.Of(entry.Kind, entry.Name) : null,
                NameColor = LandmarkGlyphs.WaystoneColor,
                NameScale = UiMetrics.CaptionScale,
            });
        }
    }

    // Ground the server has told of that no longer holds it: the list is older than the world.
    private static bool IsGone(IWorldTerrainView terrain, int tileX, int tileY, StructureKind kind)
    {
        int chunkX = Chunk2D.ToChunkCoord(tileX);
        int chunkY = Chunk2D.ToChunkCoord(tileY);
        return terrain.ChunkWorld.Told.Has(chunkX, chunkY) &&
            terrain.ChunkWorld.Chunks.TryGet(chunkX, chunkY, out _) &&
            !(terrain.ChunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) && structure.Type == kind);
    }
}
