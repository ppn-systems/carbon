// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands.Selectors;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Evaluates Minecraft-style <see cref="TargetSelector"/> queries against live players and monsters inside the
/// world tick lock (SRP).
/// </summary>
internal sealed class WorldSelectorEvaluator
{
    private readonly float _tileSize;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly PlayerRegistry _players;
    private readonly Dictionary<ulong, NpcActorProfile> _actors;
    private readonly MonsterCatalog _creatureCatalog;
    private readonly IAdminTargets _targets;

    public WorldSelectorEvaluator(
        float tileSize,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        PlayerRegistry players,
        Dictionary<ulong, NpcActorProfile> actors,
        MonsterCatalog creatureCatalog,
        IAdminTargets targets)
    {
        _tileSize = tileSize;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _players = players;
        _actors = actors;
        _creatureCatalog = creatureCatalog;
        _targets = targets;
    }

    internal WorldAdminOutcome ResolvePlayersLocked(
        WorldAdminRequest req,
        List<(ulong ConnectionId, string Name, float DistSq)> scratch)
    {
        if (!TargetSelector.TryParse(req.StringArg0, out TargetSelector? selector, out string? error) || selector is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid, error ?? req.StringArg0);
        }

        if (selector.Kind == TargetSelectorKind.Self)
        {
            PlayerState? self = _targets.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL);
            if (self is null)
            {
                return WorldAdminOutcome.Failed(OpStatus.Forbidden);
            }

            if (!selector.MatchesPlayer(self.SourceCharacter.Name, 0f))
            {
                return new WorldAdminOutcome(OpStatus.Ok, "0", string.Empty);
            }

            return new WorldAdminOutcome(
                OpStatus.Ok,
                "1",
                $"{self.Session.ConnectionId.ToString(CultureInfo.InvariantCulture)}|{self.SourceCharacter.Name}");
        }

        if (!selector.AllowsPlayers)
        {
            return new WorldAdminOutcome(OpStatus.Ok, "0", string.Empty);
        }

        PlayerState? anchor = req.ActorConnectionId != 0UL ? _targets.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL) : null;
        if (req.ActorConnectionId != 0UL && anchor is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 origin = anchor is not null
            ? _simulation.Entities.GetTransform(anchor.Entity).Position
            : _chunkWorld.SpawnWorldPosition;
        this.CollectMatchingPlayersLocked(selector, origin, includeDead: true, scratch);
        SortOrShuffleMatches(selector.Kind, scratch);

        int take = Math.Min(scratch.Count, selector.EffectiveLimit);
        if (take == 0)
        {
            return new WorldAdminOutcome(OpStatus.Ok, "0", string.Empty);
        }

        StringBuilder sb = new();
        for (int i = 0; i < take; i++)
        {
            if (i > 0)
            {
                _ = sb.Append('\n');
            }

            _ = sb.Append(scratch[i].ConnectionId.ToString(CultureInfo.InvariantCulture))
                .Append('|')
                .Append(scratch[i].Name);
        }

        return new WorldAdminOutcome(OpStatus.Ok, take.ToString(CultureInfo.InvariantCulture), sb.ToString());
    }

    internal void CollectMatchingPlayersLocked(
        TargetSelector selector,
        Vector2 origin,
        bool includeDead,
        List<(ulong ConnectionId, string Name, float DistSq)> scratch)
    {
        scratch.Clear();
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState ps = kvp.Value;
            if ((!includeDead && ps.IsDead) || !_simulation.Entities.HasTransform(ps.Entity))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(ps.Entity).Position;
            float distSq = Vector2.DistanceSquared(pos, origin);
            float distTiles = MathF.Sqrt(distSq) / _tileSize;
            if (selector.MatchesPlayer(ps.SourceCharacter.Name, distTiles))
            {
                scratch.Add((kvp.Key, ps.SourceCharacter.Name, distSq));
            }
        }
    }

    internal void CollectMatchingMonstersLocked(
        TargetSelector selector,
        Vector2 origin,
        List<ulong> scratch)
    {
        scratch.Clear();
        foreach (KeyValuePair<ulong, NpcActorProfile> kvp in _actors)
        {
            if (kvp.Value.Kind != EntityKind.Monster)
            {
                continue;
            }

            if (!_simulation.TryGetEntityByNetworkId(kvp.Key, out Entity mob) || !_simulation.Entities.IsAlive(mob))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.HasTransform(mob) ? _simulation.Entities.GetTransform(mob).Position : origin;
            float distTiles = Vector2.Distance(pos, origin) / _tileSize;
            string creatureId = this.ResolveMonsterIdLocked(kvp.Value.ArchetypeId);
            if (selector.MatchesMonster(creatureId, kvp.Value.Name, distTiles))
            {
                scratch.Add(kvp.Key);
            }
        }
    }

    internal static void SortOrShuffleMatches(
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

    private string ResolveMonsterIdLocked(ushort archetypeId)
    {
        ReadOnlySpan<MonsterDefinition> defs = _creatureCatalog.Definitions;
        for (int i = 0; i < defs.Length; i++)
        {
            if (defs[i].ArchetypeId == archetypeId)
            {
                return defs[i].Id;
            }
        }

        return string.Empty;
    }
}
