// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Duels;
using Carbon.Application.World.Replication;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked navigation and player selector evaluation handler (ADR-065).
/// </summary>
internal sealed class WorldAdminNavigationService : IAdminAct
{
    private readonly List<(ulong ConnectionId, string Name, float DistSq)> _selectorScratch = new(32);
    private readonly string _worldId;
    private readonly float _tileSize;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly AdminTargets _targets;
    private readonly WorldSelectorEvaluator _selectors;
    private readonly WorldPopulation _population;
    private readonly ICharacterChanges _characters;
    private readonly DuelService _duels;

    public WorldAdminNavigationService(
        string worldId,
        float tileSize,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        AdminTargets targets,
        WorldSelectorEvaluator selectors,
        WorldPopulation population,
        ICharacterChanges characters,
        DuelService duels)
    {
        _worldId = worldId;
        _tileSize = tileSize;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _targets = targets;
        _selectors = selectors;
        _population = population;
        _characters = characters;
        _duels = duels;
    }

    public ReadOnlySpan<WorldAdminActionKind> Kinds =>
    [
        WorldAdminActionKind.QueryPosition,
        WorldAdminActionKind.TeleportToCoords,
        WorldAdminActionKind.TeleportToPlayer,
        WorldAdminActionKind.TeleportToSpawn,
        WorldAdminActionKind.ResolvePlayerSelector,
    ];

    public WorldAdminOutcome RunLocked(WorldAdminRequest request) =>
        request.Kind == WorldAdminActionKind.QueryPosition ? this.QueryPositionLocked(request)
        : request.Kind == WorldAdminActionKind.TeleportToCoords ? this.TeleportCoordsLocked(request)
        : request.Kind == WorldAdminActionKind.TeleportToPlayer ? this.TeleportPlayerLocked(request)
        : request.Kind == WorldAdminActionKind.TeleportToSpawn ? this.TeleportSpawnLocked(request)
        : _selectors.ResolvePlayersLocked(request, _selectorScratch);

    private WorldAdminOutcome QueryPositionLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 pos = _simulation.Entities.GetTransform(target.Entity).Position;
        int tileX = (int)MathF.Floor(pos.X / _tileSize);
        int tileY = (int)MathF.Floor(pos.Y / _tileSize);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            _worldId,
            tileX.ToString(CultureInfo.InvariantCulture),
            tileY.ToString(CultureInfo.InvariantCulture));
    }

    private WorldAdminOutcome TeleportCoordsLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        float tileX = req.FloatArg0;
        float tileY = req.FloatArg1;
        bool relX = (req.IntArg0 & 1L) != 0;
        bool relY = (req.IntArg0 & 2L) != 0;
        if (relX || relY)
        {
            PlayerState origin = _targets.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL) ?? target;
            Vector2 originPos = _simulation.Entities.GetTransform(origin.Entity).Position;
            if (relX)
            {
                tileX += MathF.Floor(originPos.X / _tileSize);
            }

            if (relY)
            {
                tileY += MathF.Floor(originPos.Y / _tileSize);
            }
        }

        if (AdminTileLimits.Refuse(tileX, tileY) is { } refused)
        {
            return refused;
        }

        _duels.CancelLocked(target);
        float worldX = (tileX + 0.5f) * _tileSize;
        float worldY = (tileY + 0.5f) * _tileSize;
        this.TeleportPlayerLocked(target, new Vector2(worldX, worldY));
        return new WorldAdminOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            MathF.Floor(tileX).ToString(CultureInfo.InvariantCulture),
            MathF.Floor(tileY).ToString(CultureInfo.InvariantCulture),
            _worldId);
    }

    private WorldAdminOutcome TeleportPlayerLocked(WorldAdminRequest req)
    {
        PlayerState? mover = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        PlayerState? anchor = _targets.ResolveTargetPlayerLocked((ulong)req.IntArg0, 0UL);
        if (mover is null || anchor is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        _duels.CancelLocked(mover);
        Vector2 dest = _simulation.Entities.GetTransform(anchor.Entity).Position;
        this.TeleportPlayerLocked(mover, dest);
        int tx = (int)MathF.Floor(dest.X / _tileSize);
        int ty = (int)MathF.Floor(dest.Y / _tileSize);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            mover.SourceCharacter.Name,
            tx.ToString(CultureInfo.InvariantCulture),
            ty.ToString(CultureInfo.InvariantCulture),
            _worldId);
    }

    private WorldAdminOutcome TeleportSpawnLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        _duels.CancelLocked(target);
        Vector2 spawn = _chunkWorld.SpawnWorldPosition;
        this.TeleportPlayerLocked(target, spawn);
        int tx = (int)MathF.Floor(spawn.X / _tileSize);
        int ty = (int)MathF.Floor(spawn.Y / _tileSize);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            tx.ToString(CultureInfo.InvariantCulture),
            ty.ToString(CultureInfo.InvariantCulture),
            _worldId);
    }

    private void TeleportPlayerLocked(PlayerState target, Vector2 destWorldPos)
    {
        if (_simulation.Entities.HasTransform(target.Entity))
        {
            _simulation.Entities.GetTransform(target.Entity).Position = destWorldPos;
        }

        _simulation.EnqueueCommand(SimulationCommand.Teleport(target.Entity, destWorldPos));
        if (_simulation.Entities.HasVelocity(target.Entity))
        {
            _simulation.Entities.SetVelocity(target.Entity, new Velocity2D(0f, 0f, 5f));
        }

        target.LastStreamedChunkX = Chunk2D.ToChunkCoord((int)MathF.Floor(destWorldPos.X / _tileSize));
        target.LastStreamedChunkY = Chunk2D.ToChunkCoord((int)MathF.Floor(destWorldPos.Y / _tileSize));
        _chunkWorld.UpdateAroundPosition(destWorldPos, chunkRadius: AuthoritativeWorld.StreamChunkRadius, evictionRadius: 8, stream: target.Session.ConnectionId);
        _population.PopulateAround(destWorldPos);
        _characters.MarkDirty(target, inventoryChanged: false);
    }
}
