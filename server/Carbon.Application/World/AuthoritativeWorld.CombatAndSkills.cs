// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Quests;
using System;
using System.Globalization;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Progression.Actors;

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
        if (this.TryRecordWorldBossBlowLocked(attacker, monsterNetworkId, effectiveDamage))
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
        if (this.TryTakeKilledWorldBossLocked(monsterNetworkId))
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

    private bool DegradeActiveSlotDurabilityLocked(PlayerState state, in ItemSlot activeSlot, float loss, out ItemSlot updatedSlot) =>
        _actions.WearActiveTool(state, in activeSlot, loss, out updatedSlot);
}
