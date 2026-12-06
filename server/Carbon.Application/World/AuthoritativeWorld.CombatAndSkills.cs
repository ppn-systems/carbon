// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Progression;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;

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

    /// <summary>A player killed a monster: drop its loot (economy loot table, else its catalog drops) and grant experience.</summary>
    private void OnMonsterKilledLocked(PlayerState attacker, ulong monsterNetworkId, Vector2 position)
    {
        if (_actorsByNetworkId.Remove(monsterNetworkId, out NpcActorMeta meta))
        {
            string? resolvedTable = meta.LootTableId ?? EconomyService.ResolveLootTableId(meta.ArchetypeId);
            if (!_commerce.TryRollLoot(attacker, resolvedTable, meta.Level, monsterNetworkId, position))
            {
                DeterministicRandom dropRandom = _entropy.KeyAt(_currentTick).CreateRandom(GameplayDomain.MonsterDrop, _currentTick, monsterNetworkId);
                MonsterArchetypeSpec spec = WorldActorCatalog.GetMonsterSpec(meta.ArchetypeId);
                bool isBossFallback = spec.ArchetypeId is WorldActorCatalog.SlimeKing or WorldActorCatalog.OrcWarlord
                    or WorldActorCatalog.AbyssLeviathan or WorldActorCatalog.CrimsonOverlord or WorldActorCatalog.GlacialTitan;
                if (_commerce.ShouldDropFallbackLoot(attacker.Level, meta.Level, isBossFallback, ref dropRandom))
                {
                    ItemSlot loot = new(meta.DropItemId, Math.Max(1, meta.DropQuantity));
                    this.SpawnGroundLootLocked(position, in loot);

                    float roll = dropRandom.NextFloat();
                    if (spec.SecondaryDropItemId != 0U && spec.SecondaryDropQuantity > 0 && roll < spec.SecondaryDropChance)
                    {
                        ItemSlot secondaryLoot = new(spec.SecondaryDropItemId, spec.SecondaryDropQuantity);
                        this.SpawnGroundLootLocked(position + new Vector2(10f, 4f), in secondaryLoot);
                    }

                    float rareRoll = dropRandom.NextFloat();
                    if (spec.RareDropItemId != 0U && rareRoll < spec.RareDropChance)
                    {
                        float dur = _itemRules.Items.TryGet(spec.RareDropItemId, out ItemArchetype? rareDef)
                            ? rareDef.MaxDurability
                            : 0f;
                        ItemSlot rareLoot = new(spec.RareDropItemId, 1, 0, dur);
                        this.SpawnGroundLootLocked(position + new Vector2(-10f, 6f), in rareLoot);
                    }
                }
            }
            else
            {
                // ADR-048: Elite, Champion, and Mythic monsters grant bonus loot table rolls.
                int bonusRolls = Carbon.Creatures.Scaling.MonsterRankPolicy.GetBonusLootRolls(_creatures.Spawner.Ranks, meta.Rank);
                for (int r = 0; r < bonusRolls; r++)
                {
                    Vector2 offset = new((r - 0.5f) * 14f, (r % 2 == 0 ? 1 : -1) * 10f);
                    _ = _commerce.TryRollLoot(attacker, resolvedTable, meta.Level, monsterNetworkId + (ulong)(r + 1), position + offset);
                }
            }

            // Ultra-low chance (0.15%, scaled by level-difference penalty) to drop one of the monster's equipped items.
            MonsterEquipmentLoadout equippedLoadout = new(meta.HeadId, meta.ChestId, meta.LegsId, meta.FeetId, meta.WeaponId, meta.WeaponUpgrade, 0f, 0f, 0f);
            if (equippedLoadout.HasAny)
            {
                DeterministicRandom gearDropRng = _entropy.KeyAt(_currentTick).CreateRandom(GameplayDomain.MonsterDrop, _currentTick + 17UL, monsterNetworkId);
                bool isBossActor = meta.ArchetypeId is WorldActorCatalog.SlimeKing or WorldActorCatalog.OrcWarlord
                    or WorldActorCatalog.AbyssLeviathan or WorldActorCatalog.CrimsonOverlord or WorldActorCatalog.GlacialTitan;
                float keepMult = _commerce.ShouldDropFallbackLoot(attacker.Level, meta.Level, isBossActor, ref gearDropRng) ? 1f : 0f;
                if (keepMult > 0f && gearDropRng.NextFloat() < MonsterEquipmentPolicy.EquippedItemDropChance)
                {
                    uint droppedItemId = MonsterEquipmentPolicy.PickRandomEquippedItem(in equippedLoadout, ref gearDropRng);
                    if (droppedItemId != 0U)
                    {
                        float dur = _itemRules.Items.TryGet(droppedItemId, out ItemArchetype? droppedDef)
                            ? droppedDef.MaxDurability
                            : 0f;
                        ItemSlot gearLoot = new(droppedItemId, 1, 0, dur);
                        this.SpawnGroundLootLocked(position + new Vector2(8f, -6f), in gearLoot);
                    }
                }
            }

            this.GrantExperienceLocked(attacker, _progressionService.Config.ScaleKillExperience(meta.ExperienceReward, meta.Level, attacker.Level), out _);
            this.MarkCharacterDirtyLocked(attacker, inventoryChanged: false);
        }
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

    private void GrantExperienceLocked(PlayerState state, uint amount, out bool leveledUp)
    {
        leveledUp = false;
        if (amount == 0U || state.Level >= _progressionService.Config.MaxLevel)
        {
            return;
        }

        state.Experience += amount;
        while (state.Level < _progressionService.Config.MaxLevel)
        {
            uint needed = _progressionService.Config.GetXpToNextLevel(state.Level);
            if (state.Experience < needed)
            {
                break;
            }

            state.Experience -= needed;
            state.Level++;
            leveledUp = true;
            state.HasLeveledUpPending = true;
        }

        if (leveledUp)
        {
            // A level-up never refills vitals (killing a monster must not heal): only the max-pool growth is added.
            (float Health, float Mana, float Stamina) previousMax = VitalPools.Capture(state);
            this.RecomputeDerivedStatsLocked(state);
            VitalPools.AddGrowth(_simulation, state, previousMax);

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
        foreach (KeyValuePair<ulong, NpcActorMeta> kv in _actorsByNetworkId)
        {
            if (kv.Value.Kind != EntityKind.Npc)
            {
                continue;
            }

            NpcCapabilities caps = WorldActorCatalog.GetNpcSpec(kv.Value.ArchetypeId).Capabilities;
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
                    _ = owner.ApplyDamageToPlayerLocked(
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
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary><see cref="IPlayerActionHost"/> for <see cref="PlayerActionService"/>. Invoked inside the locked simulation tick.</summary>
    private sealed class PlayerActionHost(AuthoritativeWorld owner) : IPlayerActionHost
    {
        public void MarkCharacterDirty(PlayerState state, bool inventoryChanged) => owner.MarkCharacterDirtyLocked(state, inventoryChanged);

        public void Wake(PlayerState state) => owner.WakeLocked(state);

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

        public void ApplySkillSelfStatus(PlayerState state, SkillDefinition skill, in SkillSpec spec)
        {
            if (!owner._statusEffects.TryGetBuffer(state.Entity, out StatusEffectBuffer buffer))
            {
                buffer = owner._statusEffects.Attach(state.Entity);
            }

            if (skill.Id == SkillCatalog.VitalSurgeId && spec.VisualTier >= 2)
            {
                if (owner._statusEffects.Catalog.TryGetByKey("poisoned", out StatusEffectDefinition poisonDef))
                {
                    _ = buffer.RemoveByEffectId(poisonDef.Id);
                }

                if (owner._statusEffects.Catalog.TryGetByKey("bleeding", out StatusEffectDefinition bleedDef))
                {
                    _ = buffer.RemoveByEffectId(bleedDef.Id);
                }

                if (spec.VisualTier >= 3 && owner._statusEffects.Catalog.TryGetByKey("war_haste", out StatusEffectDefinition hasteDef))
                {
                    _ = owner._statusEffects.Apply(state.Entity, hasteDef, state.Entity, StatusSource.Skill, skill.Id, level: 1);
                }
            }

            if (!string.IsNullOrEmpty(skill.ProcEffectKey) &&
                owner._statusEffects.Catalog.TryGetByKey(skill.ProcEffectKey, out StatusEffectDefinition buffDef))
            {
                _ = owner._statusEffects.Apply(state.Entity, buffDef, state.Entity, StatusSource.Skill, skill.Id, level: spec.ProcLevel);
                if (skill.Id == SkillCatalog.IronAegisId &&
                    spec.VisualTier >= 3 &&
                    owner._statusEffects.Catalog.TryGetByKey("war_haste", out StatusEffectDefinition hasteDef))
                {
                    _ = owner._statusEffects.Apply(state.Entity, hasteDef, state.Entity, StatusSource.Skill, skill.Id, level: 2);
                }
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
