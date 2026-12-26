// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Players;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.FastTravel;

/// <summary>The places of one world a journey can lead to: the owned beds and waystones, and where a traveller is put down.</summary>
internal sealed class TravelPlaces(
    Lock gate,
    string worldId,
    PlayerRegistry players,
    ChunkWorld2D chunkWorld,
    HomeBedRule homeBeds,
    WaystoneNames names,
    WorldSurface surface) : IWaystoneWorldEndpoint
{
    private readonly ArrivalSpot _arrival = new(chunkWorld, surface.TileSize);

    /// <inheritdoc/>
    public string Id => worldId;

    /// <summary>
    /// Gets the home of the player bound to <paramref name="connectionId"/>; unset for nobody.
    /// </summary>
    public CharacterHome HomeOf(ulong connectionId)
    {
        lock (gate)
        {
            return players.TryGetByConnection(connectionId, out PlayerState? state) ? state.Home : default;
        }
    }

    /// <inheritdoc/>
    public bool IsHomeBed(ulong ownerId, int tileX, int tileY)
    {
        lock (gate)
        {
            return homeBeds.TryResolve(ownerId, tileX, tileY, out int anchorX, out int anchorY) && anchorX == tileX && anchorY == tileY;
        }
    }

    /// <summary>Gets where a traveller to the bed or waystone on the tile is put down.</summary>
    public bool TryFindArrivalBeside(int tileX, int tileY, out Vector2 position)
    {
        lock (gate)
        {
            return _arrival.TryFind(tileX, tileY, out position);
        }
    }

    /// <inheritdoc/>
    public bool TryFindOwnedBed(ulong ownerId, out int tileX, out int tileY)
    {
        lock (gate)
        {
            return chunkWorld.Construction.TryFindLowestOwnedAnchor(
                ownerId,
                chunkWorld.Buildings,
                StructureKind.WoodBed,
                out tileX,
                out tileY);
        }
    }

    /// <inheritdoc/>
    public void CollectWaystones(ulong ownerId, List<(int TileX, int TileY)> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        lock (gate)
        {
            chunkWorld.Construction.CollectOwnedAnchors(
                ownerId,
                chunkWorld.Buildings,
                StructureKind.Waystone,
                results);
        }
    }

    /// <inheritdoc/>
    public string WaystoneNameAt(int tileX, int tileY) => names.NameAt(tileX, tileY);

    /// <inheritdoc/>
    public byte BiomeAt(int tileX, int tileY) => (byte)chunkWorld.Generator.SampleTile(tileX, tileY, surface.Frequency).Biome;
}
