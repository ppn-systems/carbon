// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;

namespace Carbon.Desktop.Hud.Status.Villages;

/// <summary>Which village the hero stands in; the generator is asked again only when the hero's tile changes.</summary>
internal sealed class HeroVillage
{
    private IWorldGenerator? _generator;
    private (int X, int Y) _tile;
    private PointOfInterest? _standing;

    /// <summary>Gets the tile the hero stood on at the last <see cref="Look"/>.</summary>
    public (int X, int Y) Tile => _tile;

    /// <summary>Gets the village on the hero's tile, or <see langword="null"/>.</summary>
    public PointOfInterest? Look(IWorldTerrainView terrain)
    {
        Vector2 at = terrain.LocalPlayerInterpolatedPosition / terrain.ChunkWorld.TileSize;
        (int X, int Y) tile = ((int)MathF.Floor(at.X), (int)MathF.Floor(at.Y));
        if (!ReferenceEquals(_generator, terrain.ChunkWorld.Generator) || tile != _tile)
        {
            _generator = terrain.ChunkWorld.Generator;
            _tile = tile;
            _standing = VillageLookup.TryGetAt(terrain, tile.X, tile.Y, out PointOfInterest village) ? village : null;
        }

        return _standing;
    }
}
