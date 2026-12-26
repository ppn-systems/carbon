// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Pets;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities;
using Carbon.Creatures;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;
using Carbon.Progression.Quests;
using Carbon.Application.World.Progression;

namespace Carbon.Application.World.Combat;

/// <summary>What hurting and killing a monster pays: experience, loot, pet growth, bounties and credit.</summary>
internal sealed class MonsterRewardService
{
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly CharacterProgressionService _progression;
    private readonly EconomyService _commerce;
    private readonly WorldEnvironmentState _environment;
    private readonly CreatureSystems _creatures;
    private readonly GameplayEntropy _entropy;
    private readonly WorldTables _tables;
    private readonly BountyKillCounter _bountyKills;
    private readonly CodexDiscoveries _codex;
    private readonly WorldLifecycleEventBuffer _lifecycleEvents;
    private readonly Func<bool> _isObserved;
    private readonly FrozenDictionary<ushort, string> _monsterIdByArchetype;
    private readonly IWorldClock _clock;
    private readonly PlayerDeeds _deeds;
    private readonly ICharacterChanges _changes;
    private readonly KillClaims _claims;
    private readonly KillPower _killPower;
    private readonly PartyNearby _nearby;
    private readonly KillSpoils _spoils;
    private readonly PetAttention _petAttention;
    private readonly TameClaims _tameClaims;
    private readonly PetGrowth _petGrowth;
    private readonly string _worldId;
    private readonly bool _isArenaWorld;

    /// <summary>Initializes a new instance of the <see cref="MonsterRewardService"/> class.</summary>
    public MonsterRewardService(
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        CharacterProgressionService progression,
        EconomyService commerce,
        WorldEnvironmentState environment,
        CreatureSystems creatures,
        GameplayEntropy entropy,
        WorldTables tables,
        BountyKillCounter bountyKills,
        CodexDiscoveries codex,
        WorldLifecycleEventBuffer lifecycleEvents,
        Func<bool> isObserved,
        FrozenDictionary<ushort, string> monsterIdByArchetype,
        IWorldClock clock,
        PlayerDeeds deeds,
        ICharacterChanges changes,
        KillClaims claims,
        KillPower killPower,
        PartyNearby nearby,
        KillSpoils spoils,
        PetAttention petAttention,
        TameClaims tameClaims,
        PetGrowth petGrowth,
        string worldId,
        bool isArenaWorld)
    {
        _actorsByNetworkId = actorsByNetworkId;
        _progression = progression;
        _commerce = commerce;
        _environment = environment;
        _creatures = creatures;
        _entropy = entropy;
        _tables = tables;
        _bountyKills = bountyKills;
        _codex = codex;
        _lifecycleEvents = lifecycleEvents;
        _isObserved = isObserved;
        _monsterIdByArchetype = monsterIdByArchetype;
        _clock = clock;
        _deeds = deeds;
        _changes = changes;
        _claims = claims;
        _killPower = killPower;
        _nearby = nearby;
        _spoils = spoils;
        _petAttention = petAttention;
        _tameClaims = tameClaims;
        _petGrowth = petGrowth;
        _worldId = worldId;
        _isArenaWorld = isArenaWorld;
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

        _killPower.GrantHitLocked(attacker, monsterNetworkId, in meta, effectiveDamage, isKilled);
    }

    /// <summary>Pays the death of a monster to the player credited with it: loot, experience and credit.</summary>
    public void Pay(PlayerState attacker, ulong monsterNetworkId, in NpcActorProfile meta, Vector2 position)
    {
        // ADR-101 D3: the members near the monster when it dies share the drops, the reward and the kill credit.
        PartyShare share = _nearby.Collect(attacker, position);

        string? resolvedTable = meta.LootTableId ?? EconomyService.ResolveLootTableId(meta.ArchetypeId);
        int attackerStage = _progression.Config.StagePower.GetEquivalentStage(attacker.Power);
        if (_commerce.TryRollLoot(attacker, resolvedTable, meta.Level, monsterNetworkId, position, attackerStage, share))
        {
            // ADR-048 / ADR-068: Elite, Champion, Mythic, and Blood Moon monsters grant bonus loot table rolls.
            int bonusRolls = Carbon.Creatures.Scaling.MonsterRankPolicy.GetBonusLootRolls(_creatures.Spawner.Ranks, meta.Rank);
            if (_environment.IsBloodMoon)
            {
                bonusRolls += _creatures.Spawner.BloodMoon.BonusLootRolls;
            }
            for (int r = 0; r < bonusRolls; r++)
            {
                _ = _commerce.TryRollLoot(attacker, resolvedTable, meta.Level, monsterNetworkId, position, attackerStage, share, bonusRoll: r + 1);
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
                    ItemSlot gearLoot = _tables.ItemRules.FreshStack(droppedItemId, 1);
                    // In turn for a party, else the killer's (ADR-019 D3, ADR-101 D5).
                    _commerce.SpawnKillDrop(share.NextLootOwner(attacker), position, new Vector2(8f, -6f), in gearLoot);
                }
            }
        }

        _spoils.TryDropTreasureMap(attacker, attackerStage, in meta, monsterNetworkId, position);
        _spoils.TryDropSeasonToken(attacker, attackerStage, in meta, monsterNetworkId, position);

        _petGrowth.NoteKillLocked(attacker, meta.Level);

        _killPower.GrantRestLocked(attacker, share, in meta);

        if (_isObserved())
        {
            string monsterId = this.ResolveMonsterId(meta.ArchetypeId);
            _lifecycleEvents.Enqueue(new Carbon.Abstractions.World.WorldLifecycleEvent(
                Carbon.Abstractions.World.WorldLifecycleEventKind.MonsterKilled,
                _worldId,
                IsNight: _creatures.Spawner.IsNight,
                IsBloodMoon: _environment.IsBloodMoon,
                PlayerConnectionId: attacker.Session.ConnectionId,
                PlayerName: attacker.SourceCharacter.Name,
                PlayerLevel: (ushort)_progression.Config.StagePower.GetEquivalentStage(attacker.Power),
                MonsterId: monsterId));
        }

        _bountyKills.OnMonsterKilledLocked(attacker, meta.ArchetypeId);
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
                _bountyKills.OnMonsterKilledLocked(member, meta.ArchetypeId);
                _codex.RecordMonsterKillLocked(member, meta.ArchetypeId);
                _deeds.RecordDeed(member, AchievementDeed.MonsterKilled, meta.ArchetypeId);
                _deeds.RecordQuestDeed(member, PlayerDeed.Kill, meta.ArchetypeId);
                _changes.MarkDirty(member, inventoryChanged: false);
            }
        }
    }

    private string ResolveMonsterId(ushort archetypeId) =>
        _monsterIdByArchetype.TryGetValue(archetypeId, out string? monsterId)
            ? monsterId
            : archetypeId.ToString(CultureInfo.InvariantCulture);
}
