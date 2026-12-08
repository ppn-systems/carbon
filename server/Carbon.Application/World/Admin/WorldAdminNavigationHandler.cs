// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked navigation and player selector evaluation handler for <see cref="IWorldAdminHost"/> (ADR-065).
/// </summary>
internal sealed class WorldAdminNavigationHandler
{
    private readonly IWorldAdminHost _world;
    private readonly List<(ulong ConnectionId, string Name, float DistSq)> _selectorScratch = new(32);

    public WorldAdminNavigationHandler(IWorldAdminHost world) => _world = world;

    public AdminWorldOutcome QueryPositionLocked(AdminWorldRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 pos = _world.Simulation.Entities.GetTransform(target.Entity).Position;
        int tileX = (int)MathF.Floor(pos.X / _world.TileSize);
        int tileY = (int)MathF.Floor(pos.Y / _world.TileSize);
        return new AdminWorldOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            _world.WorldId,
            tileX.ToString(CultureInfo.InvariantCulture),
            tileY.ToString(CultureInfo.InvariantCulture));
    }

    public AdminWorldOutcome TeleportCoordsLocked(AdminWorldRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        float tileX = req.FloatArg0;
        float tileY = req.FloatArg1;
        bool relX = (req.IntArg0 & 1L) != 0;
        bool relY = (req.IntArg0 & 2L) != 0;
        if (relX || relY)
        {
            PlayerState origin = _world.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL) ?? target;
            Vector2 originPos = _world.Simulation.Entities.GetTransform(origin.Entity).Position;
            if (relX)
            {
                tileX += MathF.Floor(originPos.X / _world.TileSize);
            }

            if (relY)
            {
                tileY += MathF.Floor(originPos.Y / _world.TileSize);
            }
        }

        float worldX = (tileX + 0.5f) * _world.TileSize;
        float worldY = (tileY + 0.5f) * _world.TileSize;
        _world.TeleportPlayerLocked(target, new Vector2(worldX, worldY));
        return new AdminWorldOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            MathF.Floor(tileX).ToString(CultureInfo.InvariantCulture),
            MathF.Floor(tileY).ToString(CultureInfo.InvariantCulture),
            _world.WorldId);
    }

    public AdminWorldOutcome TeleportPlayerLocked(AdminWorldRequest req)
    {
        PlayerState? mover = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        PlayerState? anchor = _world.ResolveTargetPlayerLocked((ulong)req.IntArg0, 0UL);
        if (mover is null || anchor is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 dest = _world.Simulation.Entities.GetTransform(anchor.Entity).Position;
        _world.TeleportPlayerLocked(mover, dest);
        int tx = (int)MathF.Floor(dest.X / _world.TileSize);
        int ty = (int)MathF.Floor(dest.Y / _world.TileSize);
        return new AdminWorldOutcome(
            OpStatus.Ok,
            mover.SourceCharacter.Name,
            tx.ToString(CultureInfo.InvariantCulture),
            ty.ToString(CultureInfo.InvariantCulture),
            _world.WorldId);
    }

    public AdminWorldOutcome TeleportSpawnLocked(AdminWorldRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 spawn = _world.ChunkWorld.SpawnWorldPosition;
        _world.TeleportPlayerLocked(target, spawn);
        int tx = (int)MathF.Floor(spawn.X / _world.TileSize);
        int ty = (int)MathF.Floor(spawn.Y / _world.TileSize);
        return new AdminWorldOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            tx.ToString(CultureInfo.InvariantCulture),
            ty.ToString(CultureInfo.InvariantCulture),
            _world.WorldId);
    }

    public AdminWorldOutcome ResolvePlayerSelectorLocked(AdminWorldRequest req) =>
        WorldSelectorEvaluator.ResolvePlayersLocked(_world, req, _selectorScratch);
}
