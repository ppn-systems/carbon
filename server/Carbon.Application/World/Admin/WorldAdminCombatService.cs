// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Application.Commands.Selectors;
using Carbon.Application.World.Actors;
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
using Carbon.Simulation.Spatial;
using Carbon.Survival.Components;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked combat, creature spawning, vitals, and status-effect admin handler for <see cref="AuthoritativeWorld"/> (ADR-065).
/// </summary>
internal sealed class WorldAdminCombatService
{
    private readonly IWorldAdminContext _world;
    private readonly List<ulong> _killScratch = new(64);
    private readonly List<PlayerState> _playerKillScratch = new(16);
    private readonly List<(ulong ConnectionId, string Name, float DistSq)> _selectorScratch = new(32);

    public WorldAdminCombatService(IWorldAdminContext world) => _world = world;

    public WorldAdminOutcome SummonCreatureLocked(WorldAdminRequest req)
    {
        string monsterId = req.StringArg0.Trim();
        if (string.IsNullOrEmpty(monsterId))
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid);
        }

        if (!_world.CreatureCatalog.TryGetIndex(monsterId, out ushort monsterIdx))
        {
            bool found = false;
            ReadOnlySpan<MonsterDefinition> defs = _world.CreatureCatalog.Definitions;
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
        PlayerState? anchor = _world.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL);
        Vector2 origin = anchor is not null
            ? _world.Simulation.Entities.GetTransform(anchor.Entity).Position
            : _world.ChunkWorld.SpawnWorldPosition;
        Vector2 center = origin;
        if ((req.IntArg1 & 1L) != 0)
        {
            float tileX = (req.IntArg1 & 2L) != 0
                ? MathF.Floor(origin.X / _world.TileSize) + req.FloatArg0
                : req.FloatArg0;
            float tileY = (req.IntArg1 & 4L) != 0
                ? MathF.Floor(origin.Y / _world.TileSize) + req.FloatArg1
                : req.FloatArg1;
            center = new Vector2((tileX + 0.5f) * _world.TileSize, (tileY + 0.5f) * _world.TileSize);
        }

        MonsterDefinition def = _world.CreatureCatalog.GetDefinition(monsterIdx);
        float originDist = Vector2.Distance(center, _world.ChunkWorld.SpawnWorldPosition);
        bool isNight = _world.Creatures.Spawner.IsNight;
        ScaledMonsterStats baseStats = _world.Creatures.Spawner.Scaling.Compute(originDist, isNight, def);
        MonsterRank rank = def.IsBoss ? MonsterRank.Boss : (def.IsElite ? MonsterRank.Elite : MonsterRank.Normal);
        ScaledMonsterStats stats = MonsterRankPolicy.ApplyRank(_world.Creatures.Spawner.Ranks, in baseStats, rank);
        CellCoord cell = _world.Creatures.Spawner.GetCell(center);

        float spread = _world.TileSize * 2f;
        for (int i = 0; i < count; i++)
        {
            float angle = MathF.Tau * i / Math.Max(1, count);
            Vector2 pos = count == 1 ? center + new Vector2(_world.TileSize, 0f) : center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * spread);
            _ = MonsterFactory.Spawn(
                _world.Simulation,
                _world.CreatureCatalog,
                monsterIdx,
                pos,
                in stats,
                _world.MonsterLayer,
                _world.PlayerLayer,
                cell,
                rank,
                traits: MonsterTraits.Summoned);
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
            foreach (KeyValuePair<ulong, NpcActorProfile> kvp in _world.ActorsByNetworkId)
            {
                if (kvp.Value.Kind == EntityKind.Monster)
                {
                    _killScratch.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _killScratch.Count; i++)
            {
                ulong netId = _killScratch[i];
                if (_world.Simulation.TryGetEntityByNetworkId(netId, out Entity monster) && _world.Simulation.Entities.IsAlive(monster))
                {
                    Vector2 pos = _world.Simulation.Entities.HasTransform(monster) ? _world.Simulation.Entities.GetTransform(monster).Position : Vector2.Zero;
                    _world.QueueCombatHitLocked(pos, 0UL, netId, 999999f, 0f, false, true);
                    _world.Simulation.DespawnEntity(monster);
                    killed++;
                }

                _ = _world.ActorsByNetworkId.Remove(netId);
            }

            return new WorldAdminOutcome(OpStatus.Ok, killed.ToString(CultureInfo.InvariantCulture), "monsters");
        }

        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null || target.IsDead)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        target.IsGodMode = false;
        Vector2 deathPos = _world.Simulation.Entities.GetTransform(target.Entity).Position;
        _world.KillPlayerLocked(target, 0UL, deathPos, DeathCause.Unknown);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome HealPlayerLocked(WorldAdminRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        _world.CancelDuelLocked(target);
        if (target.IsDead)
        {
            _world.RespawnLocked(target, teleportToSanctuary: false);
        }
        else
        {
            _world.Simulation.Entities.SetHealth(target.Entity, new HealthComponent(target.Stats.MaxHealth, target.Stats.MaxHealth));
            _world.Simulation.MarkDirty(target.Entity, EntityDirtyMask.Health);
            target.RefillVitals();
            OxygenService.RefillBreath(target);
            target.IsStatsDirty = true;
            _world.MarkCharacterDirtyLocked(target, inventoryChanged: false);
        }

        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome FeedPlayerLocked(WorldAdminRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (_world.Simulation.Entities.HasComponent<NeedsComponent>(target.Entity))
        {
            ref NeedsComponent needs = ref _world.Simulation.Entities.GetComponent<NeedsComponent>(target.Entity);
            needs.Food = needs.FoodMax;
            needs.Rest = needs.RestMax;
            needs.Malnutrition = 0f;
            needs.StarvationTimer = 0f;
            needs.Hunger = HungerState.Fed;
            needs.Fatigue = RestState.Rested;
        }

        target.IsStatsDirty = true;
        _world.MarkCharacterDirtyLocked(target, inventoryChanged: false);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome ApplyStatusEffectLocked(WorldAdminRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null || target.IsDead)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        _world.CancelDuelLocked(target);
        if (!_world.StatusEffects.Catalog.TryGetByKey(req.StringArg0.Trim(), out StatusEffectDefinition def))
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid, req.StringArg0);
        }

        float duration = req.FloatArg0 > 0f ? Math.Clamp(req.FloatArg0, 1f, 3600f) : 30f;
        byte level = (byte)Math.Clamp(req.IntArg0 <= 0L ? 1L : req.IntArg0, 1L, 10L);
        _ = _world.StatusEffects.Apply(target.Entity, def, Entity.Null, StatusSource.None, 0, duration, level: level);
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
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        _world.CancelDuelLocked(target);
        _world.StatusEffects.Clear(target.Entity);
        target.StatusSyncedVersion = uint.MaxValue;
        target.IsPersistenceDirty = true;
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public WorldAdminOutcome ToggleGodModeLocked(WorldAdminRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        _world.CancelDuelLocked(target);
        target.IsGodMode = req.IntArg0 < 0L ? !target.IsGodMode : req.BoolArg;
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, Flag: target.IsGodMode);
    }

    public WorldAdminOutcome SetGameModeLocked(WorldAdminRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        _world.CancelDuelLocked(target);
        bool creative = req.IntArg0 != 0L || req.BoolArg;
        _world.SetPlayerCreativeModeLocked(target, creative);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, Flag: creative);
    }

    private WorldAdminOutcome KillSelectorLocked(WorldAdminRequest req)
    {
        if (!TargetSelector.TryParse(req.StringArg0, out TargetSelector? selector, out string? error) || selector is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid, error ?? req.StringArg0);
        }

        if (selector.Kind == TargetSelectorKind.Self)
        {
            PlayerState? self = _world.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL);
            if (self is null)
            {
                return WorldAdminOutcome.Failed(OpStatus.Forbidden);
            }

            if (!selector.MatchesPlayer(self.SourceCharacter.Name, 0f) || self.IsDead)
            {
                return WorldAdminOutcome.Failed(OpStatus.NotFound);
            }

            self.IsGodMode = false;
            Vector2 selfDeathPos = _world.Simulation.Entities.GetTransform(self.Entity).Position;
            _world.KillPlayerLocked(self, 0UL, selfDeathPos, DeathCause.Unknown);
            return new WorldAdminOutcome(OpStatus.Ok, self.SourceCharacter.Name, "player");
        }

        PlayerState? anchor = req.ActorConnectionId != 0UL ? _world.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL) : null;
        if (req.ActorConnectionId != 0UL && anchor is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 origin = anchor is not null
            ? _world.Simulation.Entities.GetTransform(anchor.Entity).Position
            : _world.ChunkWorld.SpawnWorldPosition;
        int limit = selector.EffectiveLimit;
        int totalKilled = 0;
        int killedPlayers = 0;
        string lastPlayerName = string.Empty;

        if (selector.AllowsNonPlayerEntities)
        {
            WorldSelectorEvaluator.CollectMatchingMonstersLocked(_world, selector, origin, _killScratch);
            for (int i = 0; i < _killScratch.Count && totalKilled < limit; i++)
            {
                ulong netId = _killScratch[i];
                if (_world.Simulation.TryGetEntityByNetworkId(netId, out Entity monster) && _world.Simulation.Entities.IsAlive(monster))
                {
                    Vector2 pos = _world.Simulation.Entities.HasTransform(monster) ? _world.Simulation.Entities.GetTransform(monster).Position : Vector2.Zero;
                    _world.QueueCombatHitLocked(pos, 0UL, netId, 999999f, 0f, false, true);
                    _world.Simulation.DespawnEntity(monster);
                    totalKilled++;
                }

                _ = _world.ActorsByNetworkId.Remove(netId);
            }
        }

        if (selector.AllowsPlayers && totalKilled < limit)
        {
            WorldSelectorEvaluator.CollectMatchingPlayersLocked(_world, selector, origin, includeDead: false, _selectorScratch);
            WorldSelectorEvaluator.SortOrShuffleMatches(selector.Kind, _selectorScratch);
            _playerKillScratch.Clear();
            for (int i = 0; i < _selectorScratch.Count && totalKilled < limit; i++)
            {
                if (_world.Players.TryGetByConnection(_selectorScratch[i].ConnectionId, out PlayerState? victim) && !victim.IsDead)
                {
                    _playerKillScratch.Add(victim);
                    totalKilled++;
                }
            }

            for (int i = 0; i < _playerKillScratch.Count; i++)
            {
                PlayerState victim = _playerKillScratch[i];
                victim.IsGodMode = false;
                Vector2 dPos = _world.Simulation.Entities.GetTransform(victim.Entity).Position;
                _world.KillPlayerLocked(victim, 0UL, dPos, DeathCause.Unknown);
                killedPlayers++;
                lastPlayerName = victim.SourceCharacter.Name;
            }
        }

        return killedPlayers == 1 && totalKilled == 1
            ? new WorldAdminOutcome(OpStatus.Ok, lastPlayerName, "player")
            : new WorldAdminOutcome(OpStatus.Ok, totalKilled.ToString(CultureInfo.InvariantCulture), "entities");
    }
}
