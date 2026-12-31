// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;

namespace Carbon.Desktop.Hud.Status.Villages;

/// <summary>Which village a world tile stands in, as the generator of this world places them.</summary>
internal static class VillageLookup
{
    /// <summary>Gets the name of the village whose ground covers a tile, or <see langword="null"/> on ground of none.</summary>
    public static string? NameAt(IWorldTerrainView terrain, int tileX, int tileY) =>
        TryGetAt(terrain, tileX, tileY, out PointOfInterest village)
            ? VillageNames.Of(terrain.WorldSeed, village.Type, village.TileX, village.TileY)
            : null;

    /// <summary>Finds the village whose ground covers a tile; a world without landmarks has none.</summary>
    public static bool TryGetAt(IWorldTerrainView terrain, int tileX, int tileY, out PointOfInterest village)
    {
        if (terrain.ChunkWorld.Generator is ProceduralWorldGenerator generator &&
            generator.Landmarks.TryGetAt(tileX, tileY, out village) && village.Type.IsVillage())
        {
            return true;
        }

        village = default;
        return false;
    }
}
