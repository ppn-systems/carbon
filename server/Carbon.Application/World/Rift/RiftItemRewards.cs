// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Economy;
using Carbon.Economy.Vault;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Rift;

namespace Carbon.Application.World.Rift;

/// <summary>
/// The items of a cleared rift (ADR-120): into the bag when all of them fit, else one letter that is sent only after the
/// progress which earned it is stored.
/// </summary>
internal sealed class RiftItemRewards(
    Func<GameEconomy?> economy, OutboundTickBuffer outbound, ICharacterChanges characters, IBagLocks bags)
{
    private readonly Lock _lettersGate = new();
    private List<RiftLetter> _letters = [];

    /// <summary>Gets or sets who carries letters; the host connects it once mail exists.</summary>
    public ISystemMail? Mail { get; set; }

    /// <summary>Puts the items in the player's bag, or queues them as a letter. Call under the world lock.</summary>
    /// <returns><see langword="true"/> when they go by mail.</returns>
    public bool GiveLocked(PlayerState? state, ulong connectionId, Guid characterId, string name, int shards, int scrolls)
    {
        if (this.Stacks(shards, scrolls) is not { Length: > 0 } stacks || economy()?.Items is not { } items)
        {
            return false;
        }

        if (state is not null && !bags.IsBagLocked(connectionId) && this.TryPut(state, connectionId, stacks, items))
        {
            return false;
        }

        lock (_lettersGate)
        {
            _letters.Add(new RiftLetter(characterId, name, stacks));
        }

        return true;
    }

    /// <summary>Sends the queued letters whose progress is stored; a letter that fails waits for the next call.</summary>
    public async Task SendAsync(RiftLedger ledger, Action<Exception> onFailure, CancellationToken ct)
    {
        if (this.Mail is not { } mail)
        {
            return;
        }

        List<RiftLetter> due;
        lock (_lettersGate)
        {
            if (_letters.Count == 0)
            {
                return;
            }

            due = _letters;
            _letters = [];
        }

        foreach (RiftLetter letter in due)
        {
            if (!ledger.IsUnsaved(letter.CharacterId))
            {
                try
                {
                    await mail.DeliverAsync(letter.CharacterId, letter.CharacterName, letter.Items, ct).ConfigureAwait(false);
                    continue;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    onFailure(ex);
                }
            }

            lock (_lettersGate)
            {
                _letters.Add(letter);
            }
        }
    }

    private ItemSlot[] Stacks(int shards, int scrolls)
    {
        if (economy()?.Items is not { } items)
        {
            return [];
        }

        List<ItemSlot> stacks = new(2);
        if (shards > 0 && items.TryGetByCode(RiftRules.ShardItem, out ItemCatalogEntry? shard))
        {
            stacks.Add(new ItemSlot((ushort)shard.Id, shards, 0));
        }

        if (scrolls > 0 && items.TryGetByCode(RiftRules.ScrollItem, out ItemCatalogEntry? scroll))
        {
            stacks.Add(new ItemSlot((ushort)scroll.Id, scrolls, 0));
        }

        return [.. stacks];
    }

    // All or nothing: a reward is never split between the bag and a letter.
    private bool TryPut(PlayerState state, ulong connectionId, ItemSlot[] stacks, ItemCatalog items)
    {
        InventoryContainer bag = state.Inventory;
        ItemSlot[] before = bag.Slots.ToArray();
        for (int i = 0; i < stacks.Length; i++)
        {
            int max = items.GetMaxStack(stacks[i].ItemId);
            if (GuildVaultRules.PutInBag(bag, in stacks[i], GuildVaultRules.AnySlot, max) != 0)
            {
                for (int slot = 0; slot < before.Length; slot++)
                {
                    bag.SetSlot(slot, before[slot]);
                }

                return false;
            }
        }

        for (int slot = 0; slot < before.Length; slot++)
        {
            if (before[slot] != bag.Slots[slot])
            {
                outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, (ushort)slot, bag.Slots[slot]));
            }
        }

        characters.MarkDirty(state, inventoryChanged: true);
        return true;
    }
}
