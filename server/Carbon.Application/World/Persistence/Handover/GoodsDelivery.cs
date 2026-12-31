// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Core;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Economy.Currency;
using Carbon.Economy.Handover;
using Carbon.Items.Containers;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Persistence.Handover;

/// <summary>
/// Gives a character a stack and gold, whether it is in the world or gone: live, or in the record waiting to be saved.
/// Releases no hold. Under the world lock.
/// </summary>
internal sealed class GoodsDelivery(
    PlayerRegistry players,
    WorldSimulation simulation,
    CharacterSaveQueue queued,
    BagReplicator replicator,
    BagSpill spill,
    Action<PlayerState> markInventoryDirty,
    IWorldClock clock)
{
    /// <summary>Gives what an ending names: the gold with the first stack, each stack on its own.</summary>
    public void Deliver(Guid characterId, in HandoverEnding ending)
    {
        ItemSlot[] stacks = ending.Stacks;
        this.Deliver(
            characterId,
            stacks.Length > 0 ? stacks[0] : ItemSlot.Empty,
            ending.SlotOf(0),
            ending.Gold,
            ending.Reason,
            ending.CounterpartyId);
        for (int i = 1; i < stacks.Length; i++)
        {
            this.Deliver(characterId, stacks[i], ending.SlotOf(i), 0L, ending.Reason);
        }
    }

    public void Deliver(Guid characterId, ItemSlot stack, int bagSlot, long gold, CurrencyReason reason, ulong counterparty = 0UL)
    {
        PlayerState? state = players.FindByCharacter(characterId);
        if (state is not null)
        {
            if (gold > 0L && state.Wallet.TryCredit(CurrencyKind.Gold, gold, reason, clock.CurrentTick, counterparty).IsOk)
            {
                replicator.StageWallet(state);
            }

            if (!stack.IsEmpty)
            {
                ItemSlot[] before = state.Inventory.Slots.ToArray();
                Vector2 position = simulation.Entities.HasTransform(state.Entity)
                    ? simulation.Entities.GetTransform(state.Entity).Position
                    : new Vector2(state.SourceCharacter.PositionX, state.SourceCharacter.PositionY);
                spill.Put(state.Inventory, stack, bagSlot, position, characterId, state.Session.PlayerNetworkId);
                _ = replicator.Stage(state, before);
            }

            markInventoryDirty(state);
            return;
        }

        if (!stack.IsEmpty || gold > 0L)
        {
            _ = queued.TryPatchPending(characterId, record => this.Patch(record, stack, bagSlot, gold));
        }
    }

    private CharacterRecord Patch(CharacterRecord record, ItemSlot stack, int bagSlot, long gold)
    {
        record = record with { Gold = record.Gold + gold };
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        if (!stack.IsEmpty && InventoryBinaryCodec.TryDeserializeInto(record.InventoryBlob, bag))
        {
            // Offline: the loot goes by the character, which the owner keeps across sessions.
            spill.Put(bag, stack, bagSlot, new Vector2(record.PositionX, record.PositionY), record.Id, 0UL);
            record = record with { InventoryBlob = InventoryBinaryCodec.Serialize(bag) };
        }

        return record;
    }
}
