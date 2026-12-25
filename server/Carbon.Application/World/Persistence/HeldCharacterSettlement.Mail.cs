// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Economy.Currency;
using Carbon.Economy.Vault;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Persistence;

// A letter moves several stacks at once (ADR-110).
internal sealed partial class HeldCharacterSettlement
{
    /// <summary>Builds the record as it will be once all of <paramref name="stacks"/> and <paramref name="gold"/> are received.</summary>
    public CharacterRecord BuildRecord(Players.PlayerState state, ReadOnlySpan<ItemSlot> stacks, long gold)
    {
        InventoryContainer bag = state.Inventory;
        ItemSlot[] before = bag.Slots.ToArray();
        for (int i = 0; i < stacks.Length; i++)
        {
            _ = GuildVaultRules.PutInBag(bag, in stacks[i], GuildVaultRules.AnySlot, _tables.ItemRules.GetMaxStackSize((ushort)stacks[i].ItemId));
        }

        CharacterRecord record = _persistence.BuildRecord(state, serializeInventory: true);
        for (int i = 0; i < before.Length; i++)
        {
            bag.SetSlot(i, before[i]);
        }

        return gold == 0L ? record : record with { Gold = record.Gold + gold };
    }

    /// <summary>
    /// Releases the hold and gives the character several stacks and gold, each stack to its slot of
    /// <paramref name="slots"/> when that is still free.
    /// </summary>
    public void Settle(Guid characterId, ReadOnlySpan<ItemSlot> stacks, ReadOnlySpan<int> slots, long gold, CurrencyReason reason, ulong counterparty)
    {
        this.Settle(characterId, ItemSlot.Empty, GuildVaultRules.AnySlot, gold, reason, counterparty);
        for (int i = 0; i < stacks.Length; i++)
        {
            this.Settle(characterId, stacks[i], i < slots.Length ? slots[i] : GuildVaultRules.AnySlot, 0L, reason);
        }
    }
}
