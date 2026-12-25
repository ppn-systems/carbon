// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Death;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using Carbon.Application.World.StatusEffects;
using Carbon.Creatures;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands.Selectors;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Water;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Components;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Survival.Components;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Creative;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked combat, creature spawning, vitals, and status-effect admin handler for <see cref="AuthoritativeWorld"/> (ADR-065).
/// </summary>
internal sealed class WorldAdminCombatService
{
    private readonly List<ulong> _killScratch = new(64);
    private readonly List<PlayerState> _playerKillScratch = new(16);
    private readonly List<(ulong ConnectionId, string Name, float DistSq)> _selectorScratch = new(32);
    private readonly float _tileSize;
    private readonly uint _monsterLayer;
    private readonly uint _playerLayer;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly PlayerRegistry _players;
    private readonly Dictionary<ulong, NpcActorProfile> _actors;
    private readonly MonsterCatalog _creatureCatalog;
    private readonly CreatureSystems _creatures;
    private readonly StatusEffectService _statusEffects;
    private readonly IAdminTargets _targets;
    private readonly WorldSelectorEvaluator _selectors;
    private readonly CombatService _hits;
    private readonly BoutExits _bouts;
    private readonly PlayerDeathService _death;
    private readonly PlayerRevival _revival;
    private readonly ICharacterChanges _characters;
    private readonly CreativeModes _gameModes;

    public WorldAdminCombatService(
        float tileSize,
        uint monsterLayer,
        uint playerLayer,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        PlayerRegistry players,
        Dictionary<ulong, NpcActorProfile> actors,
        MonsterCatalog creatureCatalog,
        CreatureSystems creatures,
        StatusEffectService statusEffects,
        IAdminTargets targets,
        WorldSelectorEvaluator selectors,
        CombatService hits,
        BoutExits bouts,
        PlayerDeathService death,
        PlayerRevival revival,
        ICharacterChanges characters,
        CreativeModes gameModes)
    {
        _tileSize = tileSize;
        _monsterLayer = monsterLayer;
        _playerLayer = playerLayer;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _players = players;
        _actors = actors;
        _creatureCatalog = creatureCatalog;
        _creatures = creatures;
        _statusEffects = statusEffects;
        _targets = targets;
        _selectors = selectors;
        _hits = hits;
        _bouts = bouts;
        _death = death;
        _revival = revival;
        _characters = characters;
        _gameModes = gameModes;
    }

    public WorldAdminOutcome SummonCreatureLocked(WorldAdminRequest req)
    {
        string monsterId = req.StringArg0.Trim();
        if (string.IsNullOrEmpty(monsterId))
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid);
        }

        if (!_creatureCatalog.TryGetIndex(monsterId, out ushort monsterIdx))
        {
            bool found = false;
            ReadOnlySpan<MonsterDefinition> defs = _creatureCatalog.Definitions;
            for (int i = 0; i < defs.Length; i++)
            {
                if (string.Equals(defs[i].Id, monsterId, StringComparison.OrdinalIgnoreCase))
                {
                    monsterIdx = (ushort)i;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                return WorldAdminOutcome.Failed(OpStatus.Invalid, monsterId);
            }
        }

        int count = (int)Math.Clamp(req.IntArg0 <= 0L ? 1L : req.IntArg0, 1L, 20L);
        PlayerState? anchor = _targets.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL);
        Vector2 origin = anchor is not null
            ? _simulation.Entities.GetTransform(anchor.Entity).Position
            : _chunkWorld.SpawnWorldPosition;
        Vector2 center = origin;
        if ((req.IntArg1 & 1L) != 0)
        {
            float tileX = (req.IntArg1 & 2L) != 0
                ? MathF.Floor(origin.X / _tileSize) + req.FloatArg0
                : req.FloatArg0;
            float tileY = (req.IntArg1 & 4L) != 0
                ? MathF.Floor(origin.Y / _tileSize) + req.FloatArg1
                : req.FloatArg1;
            if (AdminTileLimits.Refuse(tileX, tileY) is { } refused)
            {
                return refused;
            }

            center = new Vector2((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        }

        MonsterDefinition def = _creatureCatalog.GetDefinition(monsterIdx);
        float originDist = Vector2.Distance(center, _chunkWorld.SpawnWorldPosition);
        bool isNight = _creatures.Spawner.IsNight;
        ScaledMonsterStats baseStats = _creatures.Spawner.Scaling.Compute(originDist, isNight, def);
        MonsterRank rank = def.IsBoss ? MonsterRank.Boss : (def.IsElite ? MonsterRank.Elite : MonsterRank.Normal);
        ScaledMonsterStats stats = MonsterRankPolicy.ApplyRank(_creatures.Spawner.Ranks, in baseStats, rank);

        float spread = _tileSize * 2f;
        for (int i = 0; i < count; i++)
        {
            float angle = MathF.Tau * i / Math.Max(1, count);
            Vector2 pos = count == 1 ? center + new Vector2(_tileSize, 0f) : center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * spread);
            MonsterBirth birth = new(monsterIdx, pos, stats, _monsterLayer, _playerLayer)
            {
                Rank = rank,
                Traits = MonsterTraits.Summoned,
                IsSeen = true,
            };
            _ = MonsterFactory.Spawn(_simulation, _creatureCatalog, in birth);
        }

        return new WorldAdminOutcome(
            OpStatus.Ok,
            count.ToString(CultureInfo.InvariantCulture),
            def.Id,
            stats.Level.ToString(CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome KillTargetLocked(WorldAdminRequest req)
    {
        if (TargetSelector.LooksLikeSelector(req.StringArg0))
        {
            return this.KillSelectorLocked(req);
        }

        if (string.Equals(req.StringArg0, "monsters", StringComparison.OrdinalIgnoreCase))
        {
            int killed = 0;
            _killScratch.Clear();
            foreach (KeyValuePair<ulong, NpcActorProfile> kvp in _actors)
            {
                if (kvp.Value.Kind == EntityKind.Monster)
                {
                    _killScratch.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _killScratch.Count; i++)
            {
                ulong netId = _killScratch[i];
                if (_simulation.TryGetEntityByNetworkId(netId, out Entity monster) && _simulation.Entities.IsAlive(monster))
                {
                    Vector2 pos = _simulation.Entities.HasTransform(monster) ? _simulation.Entities.GetTransform(monster).Position : Vector2.Zero;
                    _hits.QueueCombatHit(pos, 0UL, netId, 999999f, 0f, false, true);
                    _simulation.DespawnEntity(monster);
                    killed++;
                }

                _ = _actors.Remove(netId);
            }

            return new WorldAdminOutcome(OpStatus.Ok, killed.ToString(CultureInfo.InvariantCulture), "monsters");
        }

        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null || target.IsDead)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        target.IsGodMode = false;
        Vector2 deathPos = _simulation.Entities.GetTransform(target.Entity).Position;
        _death.KillPlayerLocked(target, 0UL, deathPos, DeathCause.Unknown);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome HealPlayerLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (RefuseWarFighter(target) is { } refused)
        {
            return refused;
        }

        _bouts.LeaveBout(target);
        if (target.IsDead)
        {
            _revival.Revive(target, teleportToSanctuary: false);
        }
        else
        {
            _simulation.Entities.SetHealth(target.Entity, new HealthComponent(target.Stats.MaxHealth, target.Stats.MaxHealth));
            _simulation.MarkDirty(target.Entity, EntityDirtyMask.Health);
            target.RefillVitals();
            OxygenService.RefillBreath(target);
            target.IsStatsDirty = true;
            _characters.MarkDirty(target, inventoryChanged: false);
        }

        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome FeedPlayerLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (RefuseWarFighter(target) is { } refused)
        {
            return refused;
        }

        if (_simulation.Entities.HasComponent<NeedsComponent>(target.Entity))
        {
            ref NeedsComponent needs = ref _simulation.Entities.GetComponent<NeedsComponent>(target.Entity);
            needs.Food = needs.FoodMax;
            needs.Rest = needs.RestMax;
            needs.Malnutrition = 0f;
            needs.StarvationTimer = 0f;
            needs.Hunger = HungerState.Fed;
            needs.Fatigue = RestState.Rested;
        }

        target.IsStatsDirty = true;
        _characters.MarkDirty(target, inventoryChanged: false);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome ApplyStatusEffectLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null || target.IsDead)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (RefuseWarFighter(target) is { } refused)
        {
            return refused;
        }

        if (!_statusEffects.Catalog.TryGetByKey(req.StringArg0.Trim(), out StatusEffectDefinition def))
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid, req.StringArg0);
        }

        _bouts.LeaveBout(target);

        float duration = req.FloatArg0 > 0f ? Math.Clamp(req.FloatArg0, 1f, 3600f) : 30f;
        byte level = (byte)Math.Clamp(req.IntArg0 <= 0L ? 1L : req.IntArg0, 1L, 10L);
        _ = _statusEffects.Apply(target.Entity, def, Entity.Null, StatusSource.None, 0, duration, level: level);
        target.StatusSyncedVersion = uint.MaxValue;
        target.IsPersistenceDirty = true;
        return new WorldAdminOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            def.Key,
            duration.ToString("0", CultureInfo.InvariantCulture),
            level.ToString(CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome ClearStatusEffectsLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (RefuseWarFighter(target) is { } refused)
        {
            return refused;
        }

        _bouts.LeaveBout(target);
        _statusEffects.Clear(target.Entity);
        target.StatusSyncedVersion = uint.MaxValue;
        target.IsPersistenceDirty = true;
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome ToggleGodModeLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (RefuseWarFighter(target) is { } refused)
        {
            return refused;
        }

        _bouts.LeaveBout(target);
        target.IsGodMode = req.IntArg0 < 0L ? !target.IsGodMode : req.BoolArg;
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, Flag: target.IsGodMode);
    }

    // Taking a privilege back is refused to nobody and ends no duel: it is what the player may no longer have (ADR-137).
    public WorldAdminOutcome RevokePrivilegesLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (req.IntArg0 != 0L)
        {
            target.IsGodMode = false;
        }

        if (req.IntArg1 != 0L && target.IsCreative)
        {
            _gameModes.SetCreativeLocked(target, false);
        }

        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome SetGameModeLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (RefuseWarFighter(target) is { } refused)
        {
            return refused;
        }

        _bouts.LeaveBout(target);
        bool creative = req.IntArg0 != 0L || req.BoolArg;
        _gameModes.SetCreativeLocked(target, creative);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, Flag: creative);
    }

    // What a war fighter had before the war replaces these on the way home, so the command would only take them out (ADR-097 D5).
    private static WorldAdminOutcome? RefuseWarFighter(PlayerState target) =>
        target.Bout is War.WarFighter ? WorldAdminOutcome.Failed(OpStatus.Conflict) : null;

    private WorldAdminOutcome KillSelectorLocked(WorldAdminRequest req)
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

            if (!selector.MatchesPlayer(self.SourceCharacter.Name, 0f) || self.IsDead)
            {
                return WorldAdminOutcome.Failed(OpStatus.NotFound);
            }

            self.IsGodMode = false;
            Vector2 selfDeathPos = _simulation.Entities.GetTransform(self.Entity).Position;
            _death.KillPlayerLocked(self, 0UL, selfDeathPos, DeathCause.Unknown);
            return new WorldAdminOutcome(OpStatus.Ok, self.SourceCharacter.Name, "player");
        }

        PlayerState? anchor = req.ActorConnectionId != 0UL ? _targets.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL) : null;
        if (req.ActorConnectionId != 0UL && anchor is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 origin = anchor is not null
            ? _simulation.Entities.GetTransform(anchor.Entity).Position
            : _chunkWorld.SpawnWorldPosition;
        int limit = selector.EffectiveLimit;
        int totalKilled = 0;
        int killedPlayers = 0;
        string lastPlayerName = string.Empty;

        if (selector.AllowsNonPlayerEntities)
        {
            _selectors.CollectMatchingMonstersLocked(selector, origin, _killScratch);
            for (int i = 0; i < _killScratch.Count && totalKilled < limit; i++)
            {
                ulong netId = _killScratch[i];
                if (_simulation.TryGetEntityByNetworkId(netId, out Entity monster) && _simulation.Entities.IsAlive(monster))
                {
                    Vector2 pos = _simulation.Entities.HasTransform(monster) ? _simulation.Entities.GetTransform(monster).Position : Vector2.Zero;
                    _hits.QueueCombatHit(pos, 0UL, netId, 999999f, 0f, false, true);
                    _simulation.DespawnEntity(monster);
                    totalKilled++;
                }

                _ = _actors.Remove(netId);
            }
        }

        if (selector.AllowsPlayers && totalKilled < limit)
        {
            _selectors.CollectMatchingPlayersLocked(selector, origin, includeDead: false, _selectorScratch);
            WorldSelectorEvaluator.SortOrShuffleMatches(selector.Kind, _selectorScratch);
            _playerKillScratch.Clear();
            for (int i = 0; i < _selectorScratch.Count && totalKilled < limit; i++)
            {
                if (_players.TryGetByConnection(_selectorScratch[i].ConnectionId, out PlayerState? victim) && !victim.IsDead)
                {
                    _playerKillScratch.Add(victim);
                    totalKilled++;
                }
            }

            for (int i = 0; i < _playerKillScratch.Count; i++)
            {
                PlayerState victim = _playerKillScratch[i];
                victim.IsGodMode = false;
                Vector2 dPos = _simulation.Entities.GetTransform(victim.Entity).Position;
                _death.KillPlayerLocked(victim, 0UL, dPos, DeathCause.Unknown);
                killedPlayers++;
                lastPlayerName = victim.SourceCharacter.Name;
            }
        }

        return killedPlayers == 1 && totalKilled == 1
            ? new WorldAdminOutcome(OpStatus.Ok, lastPlayerName, "player")
            : new WorldAdminOutcome(OpStatus.Ok, totalKilled.ToString(CultureInfo.InvariantCulture), "entities");
    }
}
