// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Deeds;
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Players;
using Carbon.Application.World.Quests;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Creatures;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Application.World.Progression;

namespace Carbon.Application.World.Combat;

/// <summary>What hurting and killing a monster pays: experience, loot, pet growth, bounties and credit.</summary>
internal sealed class MonsterRewardService
{
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly CharacterProgressionService _progression;
    private readonly EconomyService _commerce;
    private readonly WorldEnvironmentState _environment;
    private readonly CreatureSystems _creatures;
    private readonly GameplayEntropy _entropy;
    private readonly WorldTables _tables;
    private readonly PartyShare _partyShare;
    private readonly WorldBountyCoordinator _worldBounties;
    private readonly CodexDiscoveries _codex;
    private readonly WorldLifecycleEventBuffer _lifecycleEvents;
    private readonly Func<bool> _isObserved;
    private readonly FrozenDictionary<ushort, string> _monsterIdByArchetype;
    private readonly IWorldClock _clock;
    private readonly PowerAwardService _power;
    private readonly PlayerDeeds _deeds;
    private readonly ICharacterChanges _changes;
    private readonly KillClaims _claims;
    private readonly PartyRewards _parties;
    private readonly KillSpoils _spoils;
    private readonly PetAttention _petAttention;
    private readonly TameClaims _tameClaims;
    private readonly PetGrowth _petGrowth;
    private readonly string _worldId;
    private readonly ushort _tickRate;
    private readonly bool _isArenaWorld;
    private readonly Action<ushort, Vector2> _monsterDied;

    /// <summary>Initializes a new instance of the <see cref="MonsterRewardService"/> class.</summary>
    public MonsterRewardService(
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        CharacterProgressionService progression,
        EconomyService commerce,
        WorldEnvironmentState environment,
        CreatureSystems creatures,
        GameplayEntropy entropy,
        WorldTables tables,
        PartyShare partyShare,
        WorldBountyCoordinator worldBounties,
        CodexDiscoveries codex,
        WorldLifecycleEventBuffer lifecycleEvents,
        Func<bool> isObserved,
        FrozenDictionary<ushort, string> monsterIdByArchetype,
        IWorldClock clock,
        PowerAwardService power,
        PlayerDeeds deeds,
        ICharacterChanges changes,
        KillClaims claims,
        PartyRewards parties,
        KillSpoils spoils,
        PetAttention petAttention,
        TameClaims tameClaims,
        PetGrowth petGrowth,
        string worldId,
        ushort tickRate,
        bool isArenaWorld,
        Action<ushort, Vector2> monsterDied)
    {
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _progression = progression;
        _commerce = commerce;
        _environment = environment;
        _creatures = creatures;
        _entropy = entropy;
        _tables = tables;
        _partyShare = partyShare;
        _worldBounties = worldBounties;
        _codex = codex;
        _lifecycleEvents = lifecycleEvents;
        _isObserved = isObserved;
        _monsterIdByArchetype = monsterIdByArchetype;
        _clock = clock;
        _power = power;
        _deeds = deeds;
        _changes = changes;
        _claims = claims;
        _parties = parties;
        _spoils = spoils;
        _petAttention = petAttention;
        _tameClaims = tameClaims;
        _petGrowth = petGrowth;
        _worldId = worldId;
        _tickRate = tickRate;
        _isArenaWorld = isArenaWorld;
        _monsterDied = monsterDied;
    }

    /// <summary>Grants per-hit experience from the monster's finite pool without paying again on the kill.</summary>
    public void OnDamaged(PlayerState attacker, ulong monsterNetworkId, float effectiveDamage, bool isKilled)
    {
        if (_isArenaWorld)
        {
            return;
        }

        // The pet fights what its owner strikes, the event boss included.
        _petAttention.NoteBlowLocked(attacker, monsterNetworkId);
        if (_claims.TryTakeBlow(attacker, monsterNetworkId, effectiveDamage))
        {
            return;
        }

        if (!_actorsByNetworkId.TryGetValue(monsterNetworkId, out NpcActorProfile meta) ||
            meta.Kind != EntityKind.Monster ||
            _claims.IsUnpaid(monsterNetworkId))
        {
            return;
        }

        meta = _tameClaims.NoteDamageLocked(attacker, monsterNetworkId, meta, effectiveDamage);

        // ADR-101 D4: a party splits the hit between the members near the monster; a lone player is paid as before.
        if (_partyShare.Roster is not null &&
            _simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity hit) &&
            _simulation.Entities.HasTransform(hit))
        {
            PartyShare share = _parties.CollectPartyShareLocked(attacker, _simulation.Entities.GetTransform(hit).Position);
            if (share.IsShared(attacker))
            {
                _actorsByNetworkId[monsterNetworkId] = meta.WithExperiencePool(
                    meta.ExperiencePool.AccrueBase(meta.MaxHealth, effectiveDamage, isKilled, out ulong basePoints));
                _parties.GrantPartyRewardLocked(share, basePoints, meta.Level);
                return;
            }
        }

        ExperiencePoolState updated = meta.ExperiencePool.GrantHit(
            _progression.Config,
            meta.MaxHealth,
            meta.Level,
            attacker.Power,
            effectiveDamage,
            isKilled,
            out ulong reward);
        _actorsByNetworkId[monsterNetworkId] = meta.WithExperiencePool(updated);

        if (reward > 0UL)
        {
            _power.Grant(attacker, reward);
        }
    }

    /// <summary>A player killed a monster: drops its loot and grants experience and credit.</summary>
    public void OnKilled(PlayerState attacker, ulong monsterNetworkId, Vector2 position)
    {
        // ADR-088 D2: a treasure guard pays nothing, so digging again cannot be farmed.
        if (_claims.TryTakeKill(monsterNetworkId))
        {
            return;
        }

        // ADR-102: the event boss pays through its own path.
        if (_claims.TryTakeBossKill(monsterNetworkId))
        {
            return;
        }

        // ADR-095 D5, ADR-106 D6: an arena monster pays nothing and counts for nothing.
        if (_isArenaWorld)
        {
            _claims.ArenaKill(position);
            _ = _actorsByNetworkId.Remove(monsterNetworkId);
            return;
        }

        if (_actorsByNetworkId.Remove(monsterNetworkId, out NpcActorProfile meta))
        {
            _monsterDied(meta.ArchetypeId, meta.HomePos); // ADR-126 D2: a dead warden frees its chest to refill.

            // ADR-096 D5: battle monsters pay nothing and count for nothing.
            if (meta.IsBattleMonster)
            {
                return;
            }

            // ADR-101 D3: the members near the monster when it dies share the drops, the reward and the kill credit.
            PartyShare share = _parties.CollectPartyShareLocked(attacker, position);

            string? resolvedTable = meta.LootTableId ?? EconomyService.ResolveLootTableId(meta.ArchetypeId);
            int attackerStage = _progression.Config.GetEquivalentStage(attacker.Power);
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
                    _ = _commerce.TryRollLoot(attacker, resolvedTable, meta.Level, monsterNetworkId, position + offset, attackerStage, share, bonusRoll: r + 1);
                }
            }

            // Ultra-low chance (0.15%, scaled by level-difference penalty) to drop one of the monster's equipped items.
            MonsterEquipmentLoadout equippedLoadout = new(meta.HeadId, meta.ChestId, meta.LegsId, meta.FeetId, meta.WeaponId, meta.WeaponUpgrade, 0f, 0f, 0f);
            if (equippedLoadout.HasAny)
            {
                DeterministicRandom gearDropRng = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(GameplayDomain.MonsterDrop, _clock.CurrentTick + 17UL, monsterNetworkId);
                bool isBossActor = meta.Rank == Carbon.Contracts.Entities.MonsterRank.Boss;
                float keepMult = _commerce.ShouldDropFallbackLoot(attackerStage, meta.Level, isBossActor, ref gearDropRng) ? 1f : 0f;
                if (keepMult > 0f && gearDropRng.NextFloat() < MonsterEquipmentPolicy.EquippedItemDropChance)
                {
                    uint droppedItemId = MonsterEquipmentPolicy.PickRandomEquippedItem(in equippedLoadout, ref gearDropRng);
                    if (droppedItemId != 0U)
                    {
                        float dur = _tables.ItemRules.Items.TryGet(droppedItemId, out ItemArchetype? droppedDef)
                            ? droppedDef.MaxDurability
                            : 0f;
                        ItemSlot gearLoot = new(droppedItemId, 1, 0, dur);
                        if (share.IsShared(attacker))
                        {
                            _commerce.SpawnOwnedDrop(share.NextLootOwner(attacker), position + new Vector2(8f, -6f), in gearLoot);
                        }
                        else
                        {
                            _spoils.DropOnGround(position + new Vector2(8f, -6f), in gearLoot);
                        }
                    }
                }
            }

            _spoils.TryDropTreasureMap(attacker, attackerStage, in meta, monsterNetworkId, position);
            _spoils.TryDropSeasonToken(attacker, attackerStage, in meta, monsterNetworkId, position);

            _petGrowth.NoteKillLocked(attacker, meta.Level);

            if (share.IsShared(attacker))
            {
                _parties.GrantPartyRewardLocked(share, meta.ExperiencePool.RemainingBase, meta.Level);
            }
            else
            {
                _ = meta.ExperiencePool.DrainRemaining(_progression.Config, meta.Level, attacker.Power, out ulong remainingReward);
                if (remainingReward > 0UL)
                {
                    _power.Grant(attacker, remainingReward);
                }
            }

            if (_isObserved())
            {
                string monsterId = this.ResolveMonsterId(meta.ArchetypeId);
                bool isBloodMoon = _environment.ActiveNightEvent == NightEventKind.BloodMoon
                    && _environment.NightEventPhase == NightEventPhase.Active;
                _lifecycleEvents.Enqueue(new Carbon.Abstractions.World.WorldLifecycleEvent(
                    Carbon.Abstractions.World.WorldLifecycleEventKind.MonsterKilled,
                    _worldId,
                    IsNight: _creatures.Spawner.IsNight,
                    IsBloodMoon: isBloodMoon,
                    PlayerConnectionId: attacker.Session.ConnectionId,
                    PlayerName: attacker.SourceCharacter.Name,
                    PlayerLevel: (ushort)_progression.Config.GetEquivalentStage(attacker.Power),
                    MonsterId: monsterId));
            }

            int dayNumber = Math.Max(1, _environment.ComputeDayNumber(_clock.CurrentTick, _tickRate));
            _worldBounties.OnMonsterKilledLocked(attacker, meta.ArchetypeId, dayNumber);
            _codex.RecordMonsterKillLocked(attacker, meta.ArchetypeId);
            _deeds.RecordDeed(attacker, AchievementDeed.MonsterKilled, meta.ArchetypeId);
            _deeds.RecordQuestDeed(attacker, PlayerDeed.Kill, meta.ArchetypeId);
            _changes.MarkDirty(attacker, inventoryChanged: false);

            // ADR-101 D6: the kill counts for every member near it; the diamond pity counter stays the killer's.
            for (int i = 0; i < share.Count; i++)
            {
                PlayerState member = share[i];
                if (member != attacker)
                {
                    _worldBounties.OnMonsterKilledLocked(member, meta.ArchetypeId, dayNumber);
                    _codex.RecordMonsterKillLocked(member, meta.ArchetypeId);
                    _deeds.RecordDeed(member, AchievementDeed.MonsterKilled, meta.ArchetypeId);
                    _deeds.RecordQuestDeed(member, PlayerDeed.Kill, meta.ArchetypeId);
                    _changes.MarkDirty(member, inventoryChanged: false);
                }
            }
        }
    }

    private string ResolveMonsterId(ushort archetypeId) =>
        _monsterIdByArchetype.TryGetValue(archetypeId, out string? monsterId)
            ? monsterId
            : archetypeId.ToString(CultureInfo.InvariantCulture);
}
