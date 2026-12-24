// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Quests;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Bouts;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Progression.Skills;
using Carbon.Progression.Actors;
using Carbon.Progression.Characters;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    private bool ApplyMonsterHitsFromScratchLocked(
        PlayerState attacker,
        Vector2 attackerPos,
        Vector2 aimDir,
        int hitCount,
        float damage,
        bool isCritical,
        float knockbackSpeed,
        bool weaponStrike = false) =>
        _combat.ApplyMonsterHits(attacker, attackerPos, aimDir, _combatHitScratch.AsSpan(0, hitCount), damage, isCritical, knockbackSpeed, weaponStrike);

    /// <summary>Grants per-hit damage experience from the monster's finite XP pool without double-awarding on kill.</summary>
    private void OnMonsterDamagedLocked(PlayerState attacker, ulong monsterNetworkId, float effectiveDamage, bool isKilled)
    {
        if (this.IsArenaWorld)
        {
            return;
        }

        // The pet fights what its owner strikes, the event boss included.
        this.NotePetOwnerTargetLocked(attacker, monsterNetworkId);
        if (_worldBoss.TryRecordBlowLocked(attacker, monsterNetworkId, effectiveDamage))
        {
            return;
        }

        if (!_actorsByNetworkId.TryGetValue(monsterNetworkId, out NpcActorProfile meta) ||
            meta.Kind != EntityKind.Monster ||
            this.IsTreasureGuardLocked(monsterNetworkId))
        {
            return;
        }

        meta = this.NoteTameDamageLocked(attacker, monsterNetworkId, meta, effectiveDamage);

        // ADR-101 D4: a party splits the hit between the members near the monster; a lone player is paid as before.
        if (_partyShare.Roster is not null &&
            _simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity hit) &&
            _simulation.Entities.HasTransform(hit))
        {
            PartyShare share = this.CollectPartyShareLocked(attacker, _simulation.Entities.GetTransform(hit).Position);
            if (share.IsShared(attacker))
            {
                _actorsByNetworkId[monsterNetworkId] = meta.WithExperiencePool(
                    meta.ExperiencePool.AccrueBase(meta.MaxHealth, effectiveDamage, isKilled, out ulong basePoints));
                this.GrantPartyRewardLocked(share, basePoints, meta.Level);
                return;
            }
        }

        ExperiencePoolState updated = meta.ExperiencePool.GrantHit(
            _progressionService.Config,
            meta.MaxHealth,
            meta.Level,
            attacker.Power,
            effectiveDamage,
            isKilled,
            out ulong reward);
        _actorsByNetworkId[monsterNetworkId] = meta.WithExperiencePool(updated);

        if (reward > 0UL)
        {
            this.GrantPowerAndPotentialLocked(attacker, reward);
        }
    }

    /// <summary>A player killed a monster: drop its loot.json table loot and grant experience.</summary>
    private void OnMonsterKilledLocked(PlayerState attacker, ulong monsterNetworkId, Vector2 position)
    {
        // ADR-088 D2: a treasure guard pays nothing, so digging again cannot be farmed.
        if (this.TryTakeKilledGuardLocked(monsterNetworkId))
        {
            return;
        }

        // ADR-102: the event boss pays through its own path.
        if (_worldBoss.TryTakeKilledLocked(monsterNetworkId))
        {
            return;
        }

        // ADR-095 D5, ADR-106 D6: an arena monster pays nothing and counts for nothing.
        if (this.IsArenaWorld)
        {
            this.OnRiftMonsterKilledLocked(position);
            _ = _actorsByNetworkId.Remove(monsterNetworkId);
            return;
        }

        if (_actorsByNetworkId.Remove(monsterNetworkId, out NpcActorProfile meta))
        {
            // ADR-096 D5: battle monsters pay nothing and count for nothing.
            if (meta.IsBattleMonster)
            {
                return;
            }

            // ADR-101 D3: the members near the monster when it dies share the drops, the reward and the kill credit.
            PartyShare share = this.CollectPartyShareLocked(attacker, position);

            string? resolvedTable = meta.LootTableId ?? EconomyService.ResolveLootTableId(meta.ArchetypeId);
            int attackerStage = _progressionService.Config.GetEquivalentStage(attacker.Power);
            if (_commerce.TryRollLoot(attacker, resolvedTable, meta.Level, monsterNetworkId, position, attackerStage, share))
            {
                // ADR-048 / ADR-068: Elite, Champion, Mythic, and Blood Moon monsters grant bonus loot table rolls.
                int bonusRolls = Carbon.Creatures.Scaling.MonsterRankPolicy.GetBonusLootRolls(_creatures.Spawner.Ranks, meta.Rank);
                if (_environment.ActiveNightEvent == NightEventKind.BloodMoon && _environment.NightEventPhase == NightEventPhase.Active)
                {
                    bonusRolls += _creatures.Spawner.BloodMoon.BonusLootRolls;
                }
                for (int r = 0; r < bonusRolls; r++)
                {
                    Vector2 offset = new((r - 0.5f) * 14f, (r % 2 == 0 ? 1 : -1) * 10f);
                    _ = _commerce.TryRollLoot(attacker, resolvedTable, meta.Level, monsterNetworkId + (ulong)(r + 1), position + offset, attackerStage, share);
                }
            }

            // Ultra-low chance (0.15%, scaled by level-difference penalty) to drop one of the monster's equipped items.
            MonsterEquipmentLoadout equippedLoadout = new(meta.HeadId, meta.ChestId, meta.LegsId, meta.FeetId, meta.WeaponId, meta.WeaponUpgrade, 0f, 0f, 0f);
            if (equippedLoadout.HasAny)
            {
                DeterministicRandom gearDropRng = _entropy.KeyAt(_currentTick).CreateRandom(GameplayDomain.MonsterDrop, _currentTick + 17UL, monsterNetworkId);
                bool isBossActor = meta.Rank == Carbon.Contracts.Entities.MonsterRank.Boss;
                float keepMult = _commerce.ShouldDropFallbackLoot(attackerStage, meta.Level, isBossActor, ref gearDropRng) ? 1f : 0f;
                if (keepMult > 0f && gearDropRng.NextFloat() < MonsterEquipmentPolicy.EquippedItemDropChance)
                {
                    uint droppedItemId = MonsterEquipmentPolicy.PickRandomEquippedItem(in equippedLoadout, ref gearDropRng);
                    if (droppedItemId != 0U)
                    {
                        float dur = _itemRules.Items.TryGet(droppedItemId, out ItemArchetype? droppedDef)
                            ? droppedDef.MaxDurability
                            : 0f;
                        ItemSlot gearLoot = new(droppedItemId, 1, 0, dur);
                        if (share.IsShared(attacker))
                        {
                            _commerce.SpawnOwnedDrop(share.NextLootOwner(attacker), position + new Vector2(8f, -6f), in gearLoot);
                        }
                        else
                        {
                            this.SpawnGroundLootLocked(position + new Vector2(8f, -6f), in gearLoot);
                        }
                    }
                }
            }

            this.TryDropTreasureMapLocked(attacker, attackerStage, in meta, monsterNetworkId, position);
            this.TryDropSeasonTokenLocked(attacker, attackerStage, in meta, monsterNetworkId, position);

            this.GrowPetLocked(attacker, meta.Level);

            if (share.IsShared(attacker))
            {
                this.GrantPartyRewardLocked(share, meta.ExperiencePool.RemainingBase, meta.Level);
            }
            else
            {
                _ = meta.ExperiencePool.DrainRemaining(_progressionService.Config, meta.Level, attacker.Power, out ulong remainingReward);
                if (remainingReward > 0UL)
                {
                    this.GrantPowerAndPotentialLocked(attacker, remainingReward);
                }
            }

            if (this.LifecycleObserver is not null)
            {
                string monsterId = this.ResolveMonsterIdLocked(meta.ArchetypeId, meta.LootTableId);
                bool isBloodMoon = _environment.ActiveNightEvent == NightEventKind.BloodMoon
                    && _environment.NightEventPhase == NightEventPhase.Active;
                _lifecycleEvents.Enqueue(new Carbon.Abstractions.World.WorldLifecycleEvent(
                    Carbon.Abstractions.World.WorldLifecycleEventKind.MonsterKilled,
                    this.WorldId,
                    IsNight: _creatures.Spawner.IsNight,
                    IsBloodMoon: isBloodMoon,
                    PlayerConnectionId: attacker.Session.ConnectionId,
                    PlayerName: attacker.SourceCharacter.Name,
                    PlayerLevel: (ushort)_progressionService.Config.GetEquivalentStage(attacker.Power),
                    MonsterId: monsterId));
            }

            int dayNumber = Math.Max(1, _environment.ComputeDayNumber(_currentTick, this.TickRate));
            _worldBounties.OnMonsterKilledLocked(attacker, meta.ArchetypeId, dayNumber);
            _codex.RecordMonsterKillLocked(attacker, meta.ArchetypeId);
            this.OnAchievementDeedLocked(attacker, AchievementDeed.MonsterKilled, meta.ArchetypeId);
            this.OnPlayerDeedLocked(attacker, PlayerDeed.Kill, meta.ArchetypeId);
            this.MarkCharacterDirtyLocked(attacker, inventoryChanged: false);

            // ADR-101 D6: the kill counts for every member near it; the diamond pity counter stays the killer's.
            for (int i = 0; i < share.Count; i++)
            {
                PlayerState member = share[i];
                if (member != attacker)
                {
                    _worldBounties.OnMonsterKilledLocked(member, meta.ArchetypeId, dayNumber);
                    _codex.RecordMonsterKillLocked(member, meta.ArchetypeId);
                    this.OnAchievementDeedLocked(member, AchievementDeed.MonsterKilled, meta.ArchetypeId);
                    this.OnPlayerDeedLocked(member, PlayerDeed.Kill, meta.ArchetypeId);
                    this.MarkCharacterDirtyLocked(member, inventoryChanged: false);
                }
            }
        }
    }

    private string ResolveMonsterIdLocked(ushort archetypeId, string? lootTableId)
    {
        if (!string.IsNullOrWhiteSpace(lootTableId))
        {
            return lootTableId;
        }

        return _monsterIdByArchetype.TryGetValue(archetypeId, out string? monsterId)
            ? monsterId
            : archetypeId.ToString(CultureInfo.InvariantCulture);
    }

    private void QueueCombatHitLocked(
        Vector2 worldPos,
        ulong attackerNetId,
        ulong defenderNetId,
        float damage,
        float remainingHealth,
        bool isCritical,
        bool isKilled,
        ushort statusEffectId = 0,
        byte statusEffectLevel = 0) =>
        _combat.QueueCombatHit(worldPos, attackerNetId, defenderNetId, damage, remainingHealth, isCritical, isKilled, statusEffectId, statusEffectLevel);

    private void GrantPowerAndPotentialLocked(PlayerState state, ulong amount)
    {
        if (amount == 0UL)
        {
            return;
        }

        ulong oldPower = state.Power;
        int oldStage = _progressionService.Config.GetEquivalentStage(oldPower);
        state.Power = state.Power <= ulong.MaxValue - amount ? state.Power + amount : ulong.MaxValue;
        state.Potential = state.Potential <= ulong.MaxValue - amount ? state.Potential + amount : ulong.MaxValue;

        bool brokeThrough = _progressionService.Config.PowerRealms.CrossedRealm(oldPower, state.Power, out _);
        if (brokeThrough)
        {
            state.HasLeveledUpPending = true;
        }

        int newStage = _progressionService.Config.GetEquivalentStage(state.Power);
        if (brokeThrough || newStage > oldStage)
        {
            this.StageLevelChangeLocked(state);
            if (_simulation.Entities.HasTransform(state.Entity))
            {
                this.EnqueueEquipmentBroadcastLocked(state, _simulation.Entities.GetTransform(state.Entity).Position);
            }
        }

        state.IsStatsDirty = true;
        state.IsPersistenceDirty = true;
    }

    private bool DegradeActiveSlotDurabilityLocked(PlayerState state, in ItemSlot activeSlot, float loss, out ItemSlot updatedSlot) =>
        _actions.WearActiveTool(state, in activeSlot, loss, out updatedSlot);

    private bool HasNearbyFriendlyNpcLocked(Vector2 worldPos, float radiusSq) =>
        this.HasNearbyNpcWithCapabilityLocked(worldPos, radiusSq, NpcCapabilities.TownGuard | NpcCapabilities.Shrine | NpcCapabilities.ForgeArtisan);

    private bool HasNearbyNpcWithCapabilityLocked(Vector2 worldPos, float radiusSq, NpcCapabilities requiredCapabilities)
    {
        if (radiusSq < 0f)
        {
            return false;
        }

        Span<Entity> nearby = stackalloc Entity[32];
        _simulation.OverlapCircle(worldPos, MathF.Sqrt(radiusSq), nearby, out int count, NpcLayer);
        if (count < nearby.Length)
        {
            for (int i = 0; i < count; i++)
            {
                Entity npcEntity = nearby[i];
                if (!_simulation.TryGetNetworkIdentity(npcEntity, out NetworkIdentity id) ||
                    !_actorsByNetworkId.TryGetValue(id.NetworkId, out NpcActorProfile meta) ||
                    meta.Kind != EntityKind.Npc)
                {
                    continue;
                }

                NpcCapabilities caps = _npcs.GetSpec(meta.ArchetypeId).Capabilities;
                if ((caps & requiredCapabilities) == 0)
                {
                    continue;
                }

                if (Vector2.DistanceSquared(worldPos, _simulation.Entities.GetTransform(npcEntity).Position) <= radiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        foreach (KeyValuePair<ulong, NpcActorProfile> kv in _actorsByNetworkId)
        {
            if (kv.Value.Kind != EntityKind.Npc)
            {
                continue;
            }

            NpcCapabilities caps = _npcs.GetSpec(kv.Value.ArchetypeId).Capabilities;
            if ((caps & requiredCapabilities) == 0)
            {
                continue;
            }

            if (_simulation.TryGetEntityByNetworkId(kv.Key, out Entity npcEntity) &&
                _simulation.Entities.HasTransform(npcEntity) &&
                Vector2.DistanceSquared(worldPos, _simulation.Entities.GetTransform(npcEntity).Position) <= radiusSq)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// <see cref="IProjectileHitHandler"/> for <see cref="ProjectileService"/>: routes hits into the world's damage
    /// pipeline. Invoked inside the locked simulation tick.
    /// </summary>
    private sealed class ProjectileHits(AuthoritativeWorld owner) : IProjectileHitHandler
    {
        public void OnMonsterHit(in ProjectileState projectile, Entity monster, Vector2 segmentStart, Vector2 shotDirection)
        {
            if (owner._players.TryGetByConnection(projectile.OwnerConnectionId, out PlayerState? ownerState))
            {
                owner._combatHitScratch[0] = monster;
                bool damaged = owner.ApplyMonsterHitsFromScratchLocked(
                    ownerState,
                    segmentStart,
                    shotDirection,
                    hitCount: 1,
                    projectile.Damage,
                    projectile.IsCritical,
                    knockbackSpeed: 85f,
                    weaponStrike: projectile.IsWeaponShot);

                if (damaged &&
                    !string.IsNullOrEmpty(projectile.ProcEffectKey) &&
                    owner._simulation.Entities.IsAlive(monster) &&
                    owner._statusEffects.Catalog.TryGetByKey(projectile.ProcEffectKey, out StatusEffectDefinition procDef))
                {
                    DeterministicRandom rng = owner._entropy.KeyAt(owner._currentTick).CreateRandom(
                        GameplayDomain.StatusProc,
                        owner._currentTick,
                        projectile.OwnerNetworkId,
                        ((ulong)(uint)projectile.Entity.Id << 32) | (uint)monster.Id);
                    if (rng.NextFloat() < projectile.ProcChance)
                    {
                        _ = owner._statusEffects.Attach(monster);
                        _ = owner._statusEffects.Apply(
                            monster,
                            procDef,
                            ownerState.Entity,
                            StatusSource.Skill,
                            projectile.VisualArchetype,
                            level: projectile.ProcLevel);
                    }
                }
            }
        }

        public bool TryHitOpponent(in ProjectileState projectile, Vector2 segmentStart, Vector2 segmentEnd, out bool duelist)
        {
            duelist = false;
            if (!owner._players.TryGetByConnection(projectile.OwnerConnectionId, out PlayerState? shooter))
            {
                return false;
            }

            BoutFighter? fighter = shooter.Bout;
            if (projectile.BoutId != 0U && (fighter?.BoutId != projectile.BoutId || !fighter.IsFighting))
            {
                // Fired in a bout that is over, or by a fighter who is down: it hits nothing.
                duelist = true;
                return true;
            }

            if (fighter is null)
            {
                return false;
            }

            duelist = true;
            PlayerState? victim = null;
            for (int i = 0; i < fighter.OpponentCount && victim is null; i++)
            {
                PlayerState opponent = fighter.OpponentAt(i);
                if (opponent.Bout is { IsFighting: true } &&
                    owner._simulation.Entities.HasTransform(opponent.Entity) &&
                    ProjectileService.DistancePointToSegmentSq(
                        owner._simulation.Entities.GetTransform(opponent.Entity).Position, segmentStart, segmentEnd, out _) <=
                    (DefaultEntityRadius + 5f) * (DefaultEntityRadius + 5f))
                {
                    victim = opponent;
                }
            }

            if (victim is null)
            {
                return false;
            }

            Entity target = victim.Entity;
            Vector2 direction = projectile.Velocity.LengthSquared() > 1e-4f ? Vector2.Normalize(projectile.Velocity) : Vector2.UnitX;
            bool damaged = owner.StrikeOpponentLocked(
                shooter,
                victim,
                segmentStart,
                direction,
                projectile.Damage,
                projectile.IsCritical,
                knockbackSpeed: 85f,
                projectile.IsWeaponShot,
                projectile.DamageKind);
            if (damaged && ReferenceEquals(shooter.Bout, fighter) && !string.IsNullOrEmpty(projectile.ProcEffectKey) &&
                owner._statusEffects.Catalog.TryGetByKey(projectile.ProcEffectKey, out StatusEffectDefinition procDef))
            {
                DeterministicRandom rng = owner._entropy.KeyAt(owner._currentTick).CreateRandom(
                    GameplayDomain.StatusProc,
                    owner._currentTick,
                    projectile.OwnerNetworkId,
                    ((ulong)(uint)projectile.Entity.Id << 32) | (uint)target.Id);
                if (rng.NextFloat() < projectile.ProcChance)
                {
                    _ = owner._statusEffects.Attach(target);
                    _ = owner._statusEffects.Apply(target, procDef, shooter.Entity, StatusSource.Skill, projectile.VisualArchetype, level: projectile.ProcLevel);
                }
            }

            return true;
        }

        public bool TryHitPlayer(in ProjectileState projectile, Vector2 segmentStart, Vector2 segmentEnd)
        {
            foreach (KeyValuePair<ulong, PlayerState> pkv in owner._players)
            {
                PlayerState player = pkv.Value;
                if (!owner._simulation.Entities.IsAlive(player.Entity) ||
                    !owner._simulation.Entities.HasTransform(player.Entity) ||
                    !owner._simulation.Entities.HasHealth(player.Entity))
                {
                    continue;
                }

                Vector2 playerPos = owner._simulation.Entities.GetTransform(player.Entity).Position;
                float hitR = DefaultEntityRadius + 5f;
                if (ProjectileService.DistancePointToSegmentSq(playerPos, segmentStart, segmentEnd, out _) <= (hitR * hitR))
                {
                    float dealt = owner.ApplyDamageToPlayerLocked(
                        player,
                        projectile.OwnerNetworkId,
                        player.Entity,
                        player.Session.PlayerNetworkId,
                        playerPos,
                        projectile.Damage,
                        owner.ResolveMonsterDamageKindLocked(projectile.OwnerNetworkId, AttackKind.Projectile),
                        projectile.ProcEffectKey,
                        projectile.ProcChance,
                        projectile.ProcLevel);
                    if (owner._simulation.TryGetEntityByNetworkId(projectile.OwnerNetworkId, out Entity shooter))
                    {
                        owner.OnRiftMonsterHit(shooter, dealt);
                    }

                    return true;
                }
            }

            return false;
        }
    }

    /// <summary><see cref="IPlayerActionContext"/> for <see cref="PlayerActionService"/>. Invoked inside the locked simulation tick.</summary>
    private sealed class PlayerActionHost(AuthoritativeWorld owner) : IPlayerActionContext
    {
        public void MarkCharacterDirty(PlayerState state, bool inventoryChanged) => owner.MarkCharacterDirtyLocked(state, inventoryChanged);

        public void Wake(PlayerState state) => owner.WakeLocked(state);

        public bool IsAboard(PlayerState state) => owner.IsAboardLocked(state);

        public bool IsRiding(PlayerState state) => owner.IsRidingLocked(state);

        public float FireworkCooldownSeconds => owner._economy?.Festivals?.FireworkCooldownSeconds ?? 3f;

        public bool TryBeginEating(PlayerState state, in ItemSlot activeSlot) => owner.TryBeginEatingActiveSlotLocked(state, in activeSlot);

        public void UsePlaceable(PlayerState state, Vector2 attackerPos, ItemSlot activeSlot, ItemArchetype archetype) =>
            owner.ProcessPlaceablePrimaryActionLocked(state, attackerPos, activeSlot, archetype);

        public void RecomputeDerivedStats(PlayerState state) => owner.RecomputeDerivedStatsLocked(state);

        public void BroadcastEquipment(PlayerState state)
        {
            if (owner._simulation.Entities.HasTransform(state.Entity))
            {
                owner.EnqueueEquipmentBroadcastLocked(state, owner._simulation.Entities.GetTransform(state.Entity).Position);
            }
        }

        public bool TryRequestHomeRecall(PlayerState state) => owner.QueueHomeRecallLocked(state);

        public bool TryStartDefence(PlayerState state) => owner._baseDefence.TryStartDefenceLocked(state);

        public bool TryResetAttributesFromConsumable(PlayerState state)
        {
            if (owner._progressionService.TryResetAttributes(state, out _) != Carbon.Contracts.Common.OpStatus.Ok)
            {
                return false;
            }

            if (owner._simulation.Entities.HasTransform(state.Entity))
            {
                Vector2 pos = owner._simulation.Entities.GetTransform(state.Entity).Position;
                owner.EnqueueEquipmentBroadcastLocked(state, pos);
                owner._combat.QueueSkillCast(pos, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)SkillCatalog.VitalSurgeId);
            }

            return true;
        }

        public bool TryUseTamingTreat(PlayerState state, uint itemId) => owner.TryUseTamingTreatLocked(state, itemId);

        public bool TryUseTreasureMap(PlayerState state, uint itemId) => owner.TryUseTreasureMapLocked(state, itemId);

        public void RecordItemDiscovered(PlayerState state, uint itemId) => owner._codex.RecordItemDiscoveredLocked(state, itemId);

        public bool StrikeOpponent(PlayerState state, PlayerState opponent, Vector2 origin, Vector2 aimDir, float damage, bool isCritical, float knockbackSpeed, bool weaponStrike, DamageKind kind) =>
            owner.StrikeOpponentLocked(state, opponent, origin, aimDir, damage, isCritical, knockbackSpeed, weaponStrike, kind);

        public void ApplySkillSelfStatus(PlayerState state, SkillDefinition skill, in SkillSpec spec)
        {
            if (!owner._statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer buffer))
            {
                buffer = owner._statusEffects.Attach(state.Entity);
            }

            if (skill.Tier2CleanseEffects is { Length: > 0 } cleanseKeys && spec.VisualTier >= 2)
            {
                for (int i = 0; i < cleanseKeys.Length; i++)
                {
                    if (owner._statusEffects.Catalog.TryGetByKey(cleanseKeys[i], out StatusEffectDefinition cleanDef))
                    {
                        _ = buffer.RemoveByEffectId(cleanDef.Id);
                    }
                }
            }

            if (!string.IsNullOrEmpty(skill.ProcEffectKey) &&
                owner._statusEffects.Catalog.TryGetByKey(skill.ProcEffectKey, out StatusEffectDefinition buffDef))
            {
                _ = owner._statusEffects.Apply(state.Entity, buffDef, state.Entity, StatusSource.Skill, skill.Id, level: spec.ProcLevel);
            }

            if (!string.IsNullOrEmpty(skill.Tier3BonusEffectKey) &&
                spec.VisualTier >= 3 &&
                owner._statusEffects.Catalog.TryGetByKey(skill.Tier3BonusEffectKey, out StatusEffectDefinition bonusDef))
            {
                _ = owner._statusEffects.Apply(
                    state.Entity,
                    bonusDef,
                    state.Entity,
                    StatusSource.Skill,
                    skill.Id,
                    level: Math.Max((byte)1, skill.Tier3BonusEffectLevel));
            }
        }

        public void ApplySkillProcToMonsters(PlayerState state, SkillDefinition skill, in SkillSpec spec, ReadOnlySpan<Entity> targets)
        {
            if (string.IsNullOrEmpty(skill.ProcEffectKey) ||
                skill.ProcChance <= 0f ||
                !owner._statusEffects.Catalog.TryGetByKey(skill.ProcEffectKey, out StatusEffectDefinition procDef))
            {
                return;
            }

            // Tier 1 skills apply status at full chance only when designed with ProcChance; higher tiers scale level/reliability.
            float chance = Math.Clamp(skill.ProcChance + ((spec.VisualTier - 1) * 0.15f), 0f, 1f);
            for (int i = 0; i < targets.Length; i++)
            {
                Entity target = targets[i];
                if (!owner._simulation.Entities.IsAlive(target))
                {
                    continue;
                }

                DeterministicRandom rng = owner._entropy.KeyAt(owner._currentTick).CreateRandom(
                    GameplayDomain.StatusProc,
                    owner._currentTick,
                    skill.Id,
                    (ulong)target.Id);
                if (rng.NextFloat() < chance)
                {
                    _ = owner._statusEffects.Attach(target);
                    _ = owner._statusEffects.Apply(target, procDef, state.Entity, StatusSource.Skill, skill.Id, level: spec.ProcLevel);
                }
            }
        }
    }
}
