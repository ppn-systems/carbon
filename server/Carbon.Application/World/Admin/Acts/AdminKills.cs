// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Admin.Selectors;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;

namespace Carbon.Application.World.Admin.Acts;

/// <summary>An operator's kill: a named player, every monster, or what a selector matches. Call under the world lock.</summary>
internal sealed class AdminKills(
    AdminTargets targets,
    AdminSlayer slayer,
    Dictionary<ulong, NpcActorProfile> actors,
    WorldSelectorEvaluator selectors,
    PlayerRegistry players) : IAdminAct
{
    private readonly List<ulong> _killScratch = new(64);
    private readonly List<PlayerState> _playerKillScratch = new(16);
    private readonly List<(ulong ConnectionId, string Name, float DistSq)> _selectorScratch = new(32);

    public ReadOnlySpan<WorldAdminActionKind> Kinds => [WorldAdminActionKind.KillTarget];

    public WorldAdminOutcome RunLocked(WorldAdminRequest request) => this.KillTargetLocked(request);

    private WorldAdminOutcome KillTargetLocked(WorldAdminRequest req)
    {
        if (TargetSelector.LooksLikeSelector(req.StringArg0))
        {
            return this.KillSelectorLocked(req);
        }

        if (string.Equals(req.StringArg0, "monsters", StringComparison.OrdinalIgnoreCase))
        {
            return this.KillMonstersLocked();
        }

        PlayerState? target = targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null || target.IsDead)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        slayer.SlayPlayerLocked(target);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    private WorldAdminOutcome KillMonstersLocked()
    {
        _killScratch.Clear();
        foreach (KeyValuePair<ulong, NpcActorProfile> kvp in actors)
        {
            if (kvp.Value.Kind == EntityKind.Monster)
            {
                _killScratch.Add(kvp.Key);
            }
        }

        int killed = 0;
        for (int i = 0; i < _killScratch.Count; i++)
        {
            if (slayer.TrySlayMonsterLocked(_killScratch[i]))
            {
                killed++;
            }
        }

        return new WorldAdminOutcome(OpStatus.Ok, killed.ToString(CultureInfo.InvariantCulture), "monsters");
    }

    private WorldAdminOutcome KillSelectorLocked(WorldAdminRequest req)
    {
        if (!TargetSelector.TryParse(req.StringArg0, out TargetSelector? selector, out string? error) || selector is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid, error ?? req.StringArg0);
        }

        if (selector.Kind == TargetSelectorKind.Self)
        {
            return this.KillSelfLocked(req, selector);
        }

        if (!targets.TrySelectorOriginLocked(req.ActorConnectionId, out Vector2 origin))
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        int limit = selector.EffectiveLimit;
        int monsters = selector.AllowsNonPlayerEntities ? this.KillMatchingMonstersLocked(selector, origin, limit) : 0;
        int killedPlayers = 0;
        string lastPlayerName = string.Empty;
        if (selector.AllowsPlayers && monsters < limit)
        {
            this.CollectVictimsLocked(selector, origin, limit - monsters);
            for (int i = 0; i < _playerKillScratch.Count; i++)
            {
                PlayerState victim = _playerKillScratch[i];
                slayer.SlayPlayerLocked(victim);
                killedPlayers++;
                lastPlayerName = victim.SourceCharacter.Name;
            }
        }

        int total = monsters + killedPlayers;
        return killedPlayers == 1 && total == 1
            ? new WorldAdminOutcome(OpStatus.Ok, lastPlayerName, "player")
            : new WorldAdminOutcome(OpStatus.Ok, total.ToString(CultureInfo.InvariantCulture), "entities");
    }

    private WorldAdminOutcome KillSelfLocked(WorldAdminRequest req, TargetSelector selector)
    {
        PlayerState? self = targets.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL);
        if (self is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.Forbidden);
        }

        if (!selector.MatchesPlayer(self.SourceCharacter.Name, 0f) || self.IsDead)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        slayer.SlayPlayerLocked(self);
        return new WorldAdminOutcome(OpStatus.Ok, self.SourceCharacter.Name, "player");
    }

    private int KillMatchingMonstersLocked(TargetSelector selector, Vector2 origin, int limit)
    {
        selectors.CollectMatchingMonstersLocked(selector, origin, _killScratch);
        int killed = 0;
        for (int i = 0; i < _killScratch.Count && killed < limit; i++)
        {
            if (slayer.TrySlayMonsterLocked(_killScratch[i]))
            {
                killed++;
            }
        }

        return killed;
    }

    // Every victim is chosen before the first one dies.
    private void CollectVictimsLocked(TargetSelector selector, Vector2 origin, int limit)
    {
        selectors.CollectMatchingPlayersLocked(selector, origin, includeDead: false, _selectorScratch);
        WorldSelectorEvaluator.SortOrShuffleMatches(selector.Kind, _selectorScratch);
        _playerKillScratch.Clear();
        for (int i = 0; i < _selectorScratch.Count && _playerKillScratch.Count < limit; i++)
        {
            if (players.TryGetByConnection(_selectorScratch[i].ConnectionId, out PlayerState? victim) && !victim.IsDead)
            {
                _playerKillScratch.Add(victim);
            }
        }
    }
}
