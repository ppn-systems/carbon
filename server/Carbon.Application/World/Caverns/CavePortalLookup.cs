// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Caverns;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Caverns;

/// <summary>Resolves cave portal sites and checks player reach to portal tiles.</summary>
internal sealed class CavePortalLookup(
    Lock gate,
    IWorldGenerator generator,
    PlayerRegistry players,
    ChunkWorld2D chunkWorld,
    WorldSimulation simulation)
{
    private const int MaxNearestCellRadius = 12;

    private readonly Lock _gate = gate;
    private readonly IWorldGenerator _generator = generator;
    private readonly PlayerRegistry _players = players;
    private readonly ChunkWorld2D _chunkWorld = chunkWorld;
    private readonly WorldSimulation _simulation = simulation;

    /// <summary>Checks whether <paramref name="tileX"/>, <paramref name="tileY"/> is a valid cave portal in this world.</summary>
    public bool TryResolvePortalAt(int tileX, int tileY, out CaveEntranceSite site)
    {
        if (_generator.Caves is { } caves)
        {
            (int cx, int cy) = CaveEntranceResolver.CellOfTile(tileX, tileY);
            CaveEntranceSite candidate = caves.GetCell(cx, cy);
            if (candidate.Exists && candidate.TileX == tileX && candidate.TileY == tileY)
            {
                site = candidate;
                return true;
            }
        }

        site = default;
        return false;
    }

    /// <summary>Finds the nearest cave entrance/exit site within 12 cells of <paramref name="fromTileX"/>, <paramref name="fromTileY"/>.</summary>
    public bool TryFindNearestSite(int fromTileX, int fromTileY, out CaveEntranceSite site)
    {
        if (_generator.Caves is { } caves)
        {
            return caves.TryFindNearest(fromTileX, fromTileY, MaxNearestCellRadius, out site);
        }

        site = default;
        return false;
    }

    /// <summary>Checks whether the player bound to <paramref name="connectionId"/> stands within reach of a cave mouth at <paramref name="tileX"/>, <paramref name="tileY"/>.</summary>
    public bool IsNearPortalTile(ulong connectionId, int tileX, int tileY)
    {
        lock (_gate)
        {
            return _players.TryGetByConnection(connectionId, out PlayerState? state) &&
                _chunkWorld.Hand.ReachesTile(
                    _simulation.Entities.GetTransform(state.Entity).Position,
                    tileX,
                    tileY,
                    InteractionReach.Of(StructureKind.CaveEntrance));
        }
    }
}
