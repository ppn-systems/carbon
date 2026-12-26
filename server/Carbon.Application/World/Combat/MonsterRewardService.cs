// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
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
    private readonly IWorldClock _clock;
    private readonly KillClaims _claims;
    private readonly KillPower _killPower;
    private readonly KillAnnouncement _announcement;
    private readonly KillCredit _credit;
    private readonly PartyNearby _nearby;
    private readonly KillSpoils _spoils;
    private readonly PetAttention _petAttention;
    private readonly TameClaims _tameClaims;
    private readonly PetGrowth _petGrowth;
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
        IWorldClock clock,
        KillClaims claims,
        KillPower killPower,
        KillAnnouncement announcement,
        KillCredit credit,
        PartyNearby nearby,
        KillSpoils spoils,
        PetAttention petAttention,
        TameClaims tameClaims,
        PetGrowth petGrowth,
        bool isArenaWorld)
    {
        _actorsByNetworkId = actorsByNetworkId;
        _progression = progression;
        _commerce = commerce;
        _environment = environment;
        _creatures = creatures;
        _entropy = entropy;
        _tables = tables;
        _clock = clock;
        _claims = claims;
        _killPower = killPower;
        _announcement = announcement;
        _credit = credit;
        _nearby = nearby;
        _spoils = spoils;
        _petAttention = petAttention;
        _tameClaims = tameClaims;
        _petGrowth = petGrowth;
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

        _announcement.AnnounceLocked(attacker, meta.ArchetypeId);
        _credit.CreditLocked(attacker, share, meta.ArchetypeId);
    }
}
