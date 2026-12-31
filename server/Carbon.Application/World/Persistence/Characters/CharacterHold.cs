// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Economy.Handover;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Persistence.Characters;

/// <summary>
/// The hold on a character's saves with the record its commit writes (ADR-085 D5, ADR-182 D4). The record never holds less
/// than the truth: what comes is in it, what left is not. Under the world lock.
/// </summary>
internal sealed class CharacterHold(
    CharacterSaveHolds holds,
    CharacterWriteLedger writes,
    Func<Guid, Task> saveHarvest,
    CharacterRecords records,
    WorldTables tables)
{
    /// <summary>Gets why the character cannot make the handover, or null.</summary>
    public HandoverRefusal? Refuses(PlayerState state, GoodsHandover handover) =>
        handover.Refuse(state.Inventory, state.Wallet, tables.ItemRules);

    /// <summary>Holds the character's saves and gets the older saves the commit must wait for.</summary>
    public Task BeginAsync(Guid characterId)
    {
        // Asked first, so the plots of an unsaved harvest are written before the commit writes the bag with its crop.
        Task harvest = saveHarvest(characterId);
        holds.Hold(characterId);
        Task written = writes.WhenIdleAsync(characterId);
        return harvest.IsCompleted ? written : Task.WhenAll(harvest, written);
    }

    /// <summary>Builds the record of the character as it will be once what comes is received.</summary>
    public CharacterRecord Record(PlayerState state, GoodsHandover handover)
    {
        InventoryContainer bag = state.Inventory;
        ItemSlot[] before = handover.Coming.Length > 0 ? bag.Slots.ToArray() : [];
        CharacterRecord record;
        try
        {
            if (handover.Coming.Length > 0)
            {
                _ = handover.PutComing(bag, tables.ItemRules);
            }

            record = records.Build(state, serializeInventory: true);
        }
        finally
        {
            for (int i = 0; i < before.Length; i++)
            {
                bag.SetSlot(i, before[i]);
            }
        }

        return handover.ComingGold == 0L ? record : record with { Gold = record.Gold + handover.ComingGold };
    }

    public void Release(Guid characterId) => holds.Release(characterId);
}
