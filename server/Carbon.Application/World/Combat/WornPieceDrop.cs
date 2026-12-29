// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy.Loot;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;
using Carbon.Progression.Actors;

namespace Carbon.Application.World.Combat;

/// <summary>
/// The ultra-low chance that a monster leaves one of the pieces it wore (0.15%, scaled by the level difference). It
/// rolls from its own key (ADR-026), so it moves no other roll. Call under the world lock.
/// </summary>
internal sealed class WornPieceDrop(IGameplayEntropy entropy, IWorldClock clock, WorldTables tables, ClaimedThrows throws)
{
    /// <summary>Rolls the worn piece of a dead monster and, when it falls, spawns it for the next in turn.</summary>
    public void TryDropLocked(
        PlayerState killer, int killerStage, PartyShare share, ulong monsterNetworkId, in NpcActorProfile meta, Vector2 position)
    {
        MonsterEquipmentLoadout worn = new(meta.HeadId, meta.ChestId, meta.LegsId, meta.FeetId, meta.WeaponId, meta.WeaponUpgrade, 0f, 0f, 0f);
        if (!worn.HasAny)
        {
            return;
        }

        DeterministicRandom rng = entropy.KeyAt(clock.CurrentTick).CreateRandom(GameplayDomain.MonsterDrop, clock.CurrentTick + 17UL, monsterNetworkId);
        if (!ItemDropKeep.Draw(tables.ItemDropLevelPenalty, meta.Level, killerStage, meta.Rank == MonsterRank.Boss, ref rng) ||
            rng.NextFloat() >= MonsterEquipmentPolicy.EquippedItemDropChance)
        {
            return;
        }

        uint itemId = MonsterEquipmentPolicy.PickRandomEquippedItem(in worn, ref rng);
        if (itemId != 0U)
        {
            ItemSlot loot = tables.ItemRules.FreshStack(itemId, 1);
            // In turn for a party, else the killer's (ADR-019 D3, ADR-101 D5).
            LootClaim claim = throws.ClaimOfKill(share.NextLootOwner(killer).Session);
            throws.Stack(position, new Vector2(8f, -6f), in loot, in claim);
        }
    }
}
