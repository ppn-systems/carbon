// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using Carbon.Abstractions.World;
using Carbon.Application.Commands.Selectors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked navigation and player selector evaluation handler for <see cref="AuthoritativeWorld"/> (ADR-065).
/// </summary>
internal sealed class WorldAdminNavigationHandler
{
    private readonly AuthoritativeWorld _world;
    private readonly List<(ulong ConnectionId, string Name, float DistSq)> _selectorScratch = new(32);

    public WorldAdminNavigationHandler(AuthoritativeWorld world) => _world = world;

    public AdminWorldOutcome QueryPositionLocked(AdminWorldRequest req)
    {
        PlayerState? target = _world.AdminResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 pos = _world.AdminSimulation.Entities.GetTransform(target.Entity).Position;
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
        PlayerState? target = _world.AdminResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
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
            PlayerState origin = _world.AdminResolveTargetPlayerLocked(req.ActorConnectionId, 0UL) ?? target;
            Vector2 originPos = _world.AdminSimulation.Entities.GetTransform(origin.Entity).Position;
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
        _world.AdminTeleportPlayerLocked(target, new Vector2(worldX, worldY));
        return new AdminWorldOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            MathF.Floor(tileX).ToString(CultureInfo.InvariantCulture),
            MathF.Floor(tileY).ToString(CultureInfo.InvariantCulture),
            _world.WorldId);
    }

    public AdminWorldOutcome TeleportPlayerLocked(AdminWorldRequest req)
    {
        PlayerState? mover = _world.AdminResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        PlayerState? anchor = _world.AdminResolveTargetPlayerLocked((ulong)req.IntArg0, 0UL);
        if (mover is null || anchor is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 dest = _world.AdminSimulation.Entities.GetTransform(anchor.Entity).Position;
        _world.AdminTeleportPlayerLocked(mover, dest);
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
        PlayerState? target = _world.AdminResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 spawn = _world.AdminChunkWorld.SpawnWorldPosition;
        _world.AdminTeleportPlayerLocked(target, spawn);
        int tx = (int)MathF.Floor(spawn.X / _world.TileSize);
        int ty = (int)MathF.Floor(spawn.Y / _world.TileSize);
        return new AdminWorldOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            tx.ToString(CultureInfo.InvariantCulture),
            ty.ToString(CultureInfo.InvariantCulture),
            _world.WorldId);
    }

    public AdminWorldOutcome ResolvePlayerSelectorLocked(AdminWorldRequest req)
    {
        if (!TargetSelector.TryParse(req.StringArg0, out TargetSelector? selector, out string? error) || selector is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.Invalid, error ?? req.StringArg0);
        }

        if (selector.Kind == TargetSelectorKind.Self)
        {
            PlayerState? self = _world.AdminResolveTargetPlayerLocked(req.ActorConnectionId, 0UL);
            if (self is null)
            {
                return AdminWorldOutcome.Failed(OpStatus.Forbidden);
            }

            if (!selector.MatchesPlayer(self.SourceCharacter.Name, 0f))
            {
                return new AdminWorldOutcome(OpStatus.Ok, "0", string.Empty);
            }

            return new AdminWorldOutcome(
                OpStatus.Ok,
                "1",
                $"{self.Session.ConnectionId.ToString(CultureInfo.InvariantCulture)}|{self.SourceCharacter.Name}");
        }

        if (!selector.AllowsPlayers)
        {
            return new AdminWorldOutcome(OpStatus.Ok, "0", string.Empty);
        }

        PlayerState? anchor = req.ActorConnectionId != 0UL ? _world.AdminResolveTargetPlayerLocked(req.ActorConnectionId, 0UL) : null;
        if (req.ActorConnectionId != 0UL && anchor is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 origin = anchor is not null
            ? _world.AdminSimulation.Entities.GetTransform(anchor.Entity).Position
            : _world.AdminChunkWorld.SpawnWorldPosition;
        _selectorScratch.Clear();
        foreach (KeyValuePair<ulong, PlayerState> kvp in _world.AdminPlayers)
        {
            PlayerState ps = kvp.Value;
            if (!_world.AdminSimulation.Entities.HasTransform(ps.Entity))
            {
                continue;
            }

            Vector2 pos = _world.AdminSimulation.Entities.GetTransform(ps.Entity).Position;
            float distSq = Vector2.DistanceSquared(pos, origin);
            float distTiles = MathF.Sqrt(distSq) / _world.TileSize;
            if (selector.MatchesPlayer(ps.SourceCharacter.Name, distTiles))
            {
                _selectorScratch.Add((kvp.Key, ps.SourceCharacter.Name, distSq));
            }
        }

        SortOrShuffleSelectorMatches(selector.Kind, _selectorScratch);
        int take = Math.Min(_selectorScratch.Count, selector.EffectiveLimit);
        if (take == 0)
        {
            return new AdminWorldOutcome(OpStatus.Ok, "0", string.Empty);
        }

        StringBuilder sb = new();
        for (int i = 0; i < take; i++)
        {
            if (i > 0)
            {
                _ = sb.Append('\n');
            }

            _ = sb.Append(_selectorScratch[i].ConnectionId.ToString(CultureInfo.InvariantCulture))
                .Append('|')
                .Append(_selectorScratch[i].Name);
        }

        return new AdminWorldOutcome(OpStatus.Ok, take.ToString(CultureInfo.InvariantCulture), sb.ToString());
    }

    internal static void SortOrShuffleSelectorMatches(
        TargetSelectorKind kind,
        List<(ulong ConnectionId, string Name, float DistSq)> matches)
    {
        if (matches.Count <= 1)
        {
            return;
        }

        if (kind == TargetSelectorKind.NearestPlayer)
        {
            matches.Sort(static (a, b) => a.DistSq.CompareTo(b.DistSq));
        }
        else if (kind == TargetSelectorKind.RandomPlayer)
        {
            for (int i = matches.Count - 1; i > 0; i--)
            {
                int j = Random.Shared.Next(i + 1);
                (matches[i], matches[j]) = (matches[j], matches[i]);
            }
        }
        else
        {
            matches.Sort(static (a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        }
    }
}
