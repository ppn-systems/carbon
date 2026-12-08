// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.Commands.Selectors;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Water;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.Spatial;
using Carbon.Survival.Components;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked combat, creature spawning, vitals, and status-effect admin handler for <see cref="AuthoritativeWorld"/> (ADR-065).
/// </summary>
internal sealed class WorldAdminCombatHandler
{
    private readonly AuthoritativeWorld _world;
    private readonly List<ulong> _killScratch = new(64);
    private readonly List<PlayerState> _playerKillScratch = new(16);
    private readonly List<(ulong ConnectionId, string Name, float DistSq)> _selectorScratch = new(32);

    public WorldAdminCombatHandler(AuthoritativeWorld world) => _world = world;

    public AdminWorldOutcome SummonCreatureLocked(AdminWorldRequest req)
    {
        string monsterId = req.StringArg0.Trim();
        if (string.IsNullOrEmpty(monsterId))
        {
            return AdminWorldOutcome.Failed(OpStatus.Invalid);
        }

        if (!_world.AdminCreatureCatalog.TryGetIndex(monsterId, out ushort monsterIdx))
        {
            bool found = false;
            ReadOnlySpan<MonsterDefinition> defs = _world.AdminCreatureCatalog.Definitions;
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
                return AdminWorldOutcome.Failed(OpStatus.Invalid, monsterId);
            }
        }

        int count = (int)Math.Clamp(req.IntArg0 <= 0L ? 1L : req.IntArg0, 1L, 20L);
        PlayerState? anchor = _world.AdminResolveTargetPlayerLocked(req.ActorConnectionId, 0UL);
        Vector2 origin = anchor is not null
            ? _world.AdminSimulation.Entities.GetTransform(anchor.Entity).Position
            : _world.AdminChunkWorld.SpawnWorldPosition;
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

        MonsterDefinition def = _world.AdminCreatureCatalog.GetDefinition(monsterIdx);
        float originDist = Vector2.Distance(center, _world.AdminChunkWorld.SpawnWorldPosition);
        bool isNight = _world.AdminCreatures.Spawner.IsNight;
        ScaledMonsterStats baseStats = _world.AdminCreatures.Spawner.Scaling.Compute(originDist, isNight, def);
        MonsterRank rank = def.IsBoss ? MonsterRank.Boss : (def.IsElite ? MonsterRank.Elite : MonsterRank.Normal);
        ScaledMonsterStats stats = MonsterRankPolicy.ApplyRank(_world.AdminCreatures.Spawner.Ranks, in baseStats, rank);
        CellCoord cell = _world.AdminCreatures.Spawner.GetCell(center);

        float spread = _world.TileSize * 2f;
        for (int i = 0; i < count; i++)
        {
            float angle = MathF.Tau * i / Math.Max(1, count);
            Vector2 pos = count == 1 ? center + new Vector2(_world.TileSize, 0f) : center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * spread);
            _ = MonsterFactory.Spawn(
                _world.AdminSimulation,
                _world.AdminCreatureCatalog,
                monsterIdx,
                pos,
                in stats,
                AuthoritativeWorld.AdminMonsterLayer,
                AuthoritativeWorld.AdminPlayerLayer,
                cell,
                rank);
        }

        return new AdminWorldOutcome(
            OpStatus.Ok,
            count.ToString(CultureInfo.InvariantCulture),
            def.Id,
            stats.Level.ToString(CultureInfo.InvariantCulture));
    }

    public AdminWorldOutcome KillTargetLocked(AdminWorldRequest req)
    {
        if (TargetSelector.LooksLikeSelector(req.StringArg0))
        {
            return this.KillSelectorLocked(req);
        }

        if (string.Equals(req.StringArg0, "monsters", StringComparison.OrdinalIgnoreCase))
        {
            int killed = 0;
            _killScratch.Clear();
            foreach (KeyValuePair<ulong, NpcActorMeta> kvp in _world.AdminActorsByNetworkId)
            {
                if (kvp.Value.Kind == EntityKind.Monster)
                {
                    _killScratch.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _killScratch.Count; i++)
            {
                ulong netId = _killScratch[i];
                if (_world.AdminSimulation.TryGetEntityByNetworkId(netId, out Entity monster) && _world.AdminSimulation.Entities.IsAlive(monster))
                {
                    Vector2 pos = _world.AdminSimulation.Entities.HasTransform(monster) ? _world.AdminSimulation.Entities.GetTransform(monster).Position : Vector2.Zero;
                    _world.AdminQueueCombatHitLocked(pos, 0UL, netId, 999999f, 0f, false, true);
                    _world.AdminSimulation.DespawnEntity(monster);
                    killed++;
                }

                _ = _world.AdminActorsByNetworkId.Remove(netId);
            }

            return new AdminWorldOutcome(OpStatus.Ok, killed.ToString(CultureInfo.InvariantCulture), "monsters");
        }

        PlayerState? target = _world.AdminResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null || target.IsDead)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        target.IsGodMode = false;
        Vector2 deathPos = _world.AdminSimulation.Entities.GetTransform(target.Entity).Position;
        _world.AdminKillPlayerLocked(target, 0UL, deathPos, DeathCause.Unknown);
        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public AdminWorldOutcome HealPlayerLocked(AdminWorldRequest req)
    {
        PlayerState? target = _world.AdminResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        if (target.IsDead)
        {
            _world.AdminRespawnLocked(target, teleportToSanctuary: false);
        }
        else
        {
            _world.AdminSimulation.Entities.SetHealth(target.Entity, new HealthComponent(target.Stats.MaxHealth, target.Stats.MaxHealth));
            _world.AdminSimulation.MarkDirty(target.Entity, EntityDirtyMask.Health);
            target.RefillVitals();
            OxygenService.RefillBreath(target);
            target.IsStatsDirty = true;
            _world.AdminMarkCharacterDirtyLocked(target, inventoryChanged: false);
        }

        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public AdminWorldOutcome FeedPlayerLocked(AdminWorldRequest req)
    {
        PlayerState? target = _world.AdminResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        if (_world.AdminSimulation.Entities.HasComponent<NeedsComponent>(target.Entity))
        {
            ref NeedsComponent needs = ref _world.AdminSimulation.Entities.GetComponent<NeedsComponent>(target.Entity);
            needs.Food = needs.FoodMax;
            needs.Rest = needs.RestMax;
            needs.Malnutrition = 0f;
            needs.StarvationTimer = 0f;
            needs.Hunger = HungerState.Fed;
            needs.Fatigue = RestState.Rested;
        }

        target.IsStatsDirty = true;
        _world.AdminMarkCharacterDirtyLocked(target, inventoryChanged: false);
        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public AdminWorldOutcome ApplyStatusEffectLocked(AdminWorldRequest req)
    {
        PlayerState? target = _world.AdminResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null || target.IsDead)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        if (!_world.AdminStatusEffects.Catalog.TryGetByKey(req.StringArg0.Trim(), out StatusEffectDefinition def))
        {
            return AdminWorldOutcome.Failed(OpStatus.Invalid, req.StringArg0);
        }

        float duration = req.FloatArg0 > 0f ? Math.Clamp(req.FloatArg0, 1f, 3600f) : 30f;
        byte level = (byte)Math.Clamp(req.IntArg0 <= 0L ? 1L : req.IntArg0, 1L, 10L);
        _ = _world.AdminStatusEffects.Apply(target.Entity, def, Entity.Null, StatusSource.None, 0, duration, level: level);
        target.StatusSyncedVersion = uint.MaxValue;
        target.IsPersistenceDirty = true;
        return new AdminWorldOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            def.Key,
            duration.ToString("0", CultureInfo.InvariantCulture),
            level.ToString(CultureInfo.InvariantCulture));
    }

    public AdminWorldOutcome ClearStatusEffectsLocked(AdminWorldRequest req)
    {
        PlayerState? target = _world.AdminResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        _world.AdminStatusEffects.Clear(target.Entity);
        target.StatusSyncedVersion = uint.MaxValue;
        target.IsPersistenceDirty = true;
        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    public AdminWorldOutcome ToggleGodModeLocked(AdminWorldRequest req)
    {
        PlayerState? target = _world.AdminResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        target.IsGodMode = req.IntArg0 < 0L ? !target.IsGodMode : req.BoolArg;
        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name, Flag: target.IsGodMode);
    }

    private AdminWorldOutcome KillSelectorLocked(AdminWorldRequest req)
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

            if (!selector.MatchesPlayer(self.SourceCharacter.Name, 0f) || self.IsDead)
            {
                return AdminWorldOutcome.Failed(OpStatus.NotFound);
            }

            self.IsGodMode = false;
            Vector2 selfDeathPos = _world.AdminSimulation.Entities.GetTransform(self.Entity).Position;
            _world.AdminKillPlayerLocked(self, 0UL, selfDeathPos, DeathCause.Unknown);
            return new AdminWorldOutcome(OpStatus.Ok, self.SourceCharacter.Name, "player");
        }

        PlayerState? anchor = req.ActorConnectionId != 0UL ? _world.AdminResolveTargetPlayerLocked(req.ActorConnectionId, 0UL) : null;
        if (req.ActorConnectionId != 0UL && anchor is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 origin = anchor is not null
            ? _world.AdminSimulation.Entities.GetTransform(anchor.Entity).Position
            : _world.AdminChunkWorld.SpawnWorldPosition;
        int limit = selector.EffectiveLimit;
        int totalKilled = 0;
        int killedPlayers = 0;
        string lastPlayerName = string.Empty;

        if (selector.AllowsNonPlayerEntities)
        {
            _killScratch.Clear();
            foreach (KeyValuePair<ulong, NpcActorMeta> kvp in _world.AdminActorsByNetworkId)
            {
                if (kvp.Value.Kind != EntityKind.Monster)
                {
                    continue;
                }

                if (!_world.AdminSimulation.TryGetEntityByNetworkId(kvp.Key, out Entity mob) || !_world.AdminSimulation.Entities.IsAlive(mob))
                {
                    continue;
                }

                Vector2 pos = _world.AdminSimulation.Entities.HasTransform(mob) ? _world.AdminSimulation.Entities.GetTransform(mob).Position : origin;
                float distTiles = Vector2.Distance(pos, origin) / _world.TileSize;
                string creatureId = this.ResolveMonsterIdLocked(kvp.Value.ArchetypeId);
                if (selector.MatchesMonster(creatureId, kvp.Value.Name, distTiles))
                {
                    _killScratch.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _killScratch.Count && totalKilled < limit; i++)
            {
                ulong netId = _killScratch[i];
                if (_world.AdminSimulation.TryGetEntityByNetworkId(netId, out Entity monster) && _world.AdminSimulation.Entities.IsAlive(monster))
                {
                    Vector2 pos = _world.AdminSimulation.Entities.HasTransform(monster) ? _world.AdminSimulation.Entities.GetTransform(monster).Position : Vector2.Zero;
                    _world.AdminQueueCombatHitLocked(pos, 0UL, netId, 999999f, 0f, false, true);
                    _world.AdminSimulation.DespawnEntity(monster);
                    totalKilled++;
                }

                _ = _world.AdminActorsByNetworkId.Remove(netId);
            }
        }

        if (selector.AllowsPlayers && totalKilled < limit)
        {
            _selectorScratch.Clear();
            _playerKillScratch.Clear();
            foreach (KeyValuePair<ulong, PlayerState> kvp in _world.AdminPlayers)
            {
                PlayerState ps = kvp.Value;
                if (ps.IsDead || !_world.AdminSimulation.Entities.HasTransform(ps.Entity))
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

            WorldAdminNavigationHandler.SortOrShuffleSelectorMatches(selector.Kind, _selectorScratch);
            for (int i = 0; i < _selectorScratch.Count && totalKilled < limit; i++)
            {
                if (_world.AdminPlayers.TryGetByConnection(_selectorScratch[i].ConnectionId, out PlayerState? victim) && !victim.IsDead)
                {
                    _playerKillScratch.Add(victim);
                    totalKilled++;
                }
            }

            for (int i = 0; i < _playerKillScratch.Count; i++)
            {
                PlayerState victim = _playerKillScratch[i];
                victim.IsGodMode = false;
                Vector2 dPos = _world.AdminSimulation.Entities.GetTransform(victim.Entity).Position;
                _world.AdminKillPlayerLocked(victim, 0UL, dPos, DeathCause.Unknown);
                killedPlayers++;
                lastPlayerName = victim.SourceCharacter.Name;
            }
        }

        return killedPlayers == 1 && totalKilled == 1
            ? new AdminWorldOutcome(OpStatus.Ok, lastPlayerName, "player")
            : new AdminWorldOutcome(OpStatus.Ok, totalKilled.ToString(CultureInfo.InvariantCulture), "entities");
    }

    private string ResolveMonsterIdLocked(ushort archetypeId)
    {
        ReadOnlySpan<MonsterDefinition> defs = _world.AdminCreatureCatalog.Definitions;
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
