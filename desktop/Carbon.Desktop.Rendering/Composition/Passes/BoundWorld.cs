// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>The world the renderer draws and the houses that are followed in it.</summary>
internal sealed class BoundWorld
{
    // Half the side of the box around the hero whose houses are surveyed when asked between frames.
    private const float Around = 320f;

    private PointOfInterestResolver? _landmarks;
    private ChunkWorld2D? _chunks;
    private ulong _seed;

    /// <summary>Gets the houses; none before a world is bound.</summary>
    public Houses? Houses { get; private set; }

    /// <summary>Binds the world, unless it is the one bound already.</summary>
    /// <returns>Whether another world was bound.</returns>
    public bool TryBind(IWorldTerrainView world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (this.Houses is not null &&
            _seed == world.WorldSeed &&
            ReferenceEquals(_chunks, world.ChunkWorld) &&
            ReferenceEquals(_landmarks, world.ChunkWorld.Generator.Landmarks))
        {
            return false;
        }

        _landmarks = world.ChunkWorld.Generator.Landmarks;
        this.Houses = new Houses(world.ChunkWorld.TileSize, world.ChunkWorld.Generator);
        _seed = world.WorldSeed;
        _chunks = world.ChunkWorld;
        return true;
    }

    /// <summary>
    /// Gets the building around a position: a room of the building grid (village buildings, shrines, player builds).
    /// </summary>
    public bool TryGetBuildingAt(Vector2 position, out RectangleF room)
    {
        if (this.Houses is { } houses)
        {
            if (_chunks is not null)
            {
                houses.Survey.Refresh(
                    _chunks.Buildings, new ViewBounds(position.X - Around, position.Y - Around, position.X + Around, position.Y + Around));
            }

            if (houses.Place.TryGetBuildingBounds(_chunks?.Buildings, position, out room))
            {
                return true;
            }
        }

        room = default;
        return false;
    }
}
