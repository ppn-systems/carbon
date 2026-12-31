// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Biomes;
using Carbon.Maps.Data;

namespace Carbon.Maps.Worlds;

/// <summary>The ground of a hand-crafted map: its tiles, and open sky everywhere the map does not cover.</summary>
internal sealed class HandCraftedTerrain
{
    private static readonly MapTile s_defaultSkyTile =
        new(BiomeKind.SkyAbyss, 0.0f, 0.45f, 0.50f, IsSolid: true, Variant: 0, HeightLevel: 0);

    private readonly MapTile[] _tiles;

    /// <summary>Initializes a new instance of the <see cref="HandCraftedTerrain"/> class.</summary>
    public HandCraftedTerrain(HandCraftedMapArea area, MapTile[] tiles)
    {
        this.Area = area;
        _tiles = tiles;
    }

    /// <summary>Gets the tiles of the world the map covers.</summary>
    public HandCraftedMapArea Area { get; }

    /// <summary>Samples the tile at a world position.</summary>
    public MapTile SampleTile(int worldX, int worldY) =>
        this.Area.TryIndexOf(worldX, worldY, out int index)
            ? _tiles[index]
            : s_defaultSkyTile with { Variant = HandCraftedMapTemplate.ComputeTileVariant(worldX, worldY) };
}
