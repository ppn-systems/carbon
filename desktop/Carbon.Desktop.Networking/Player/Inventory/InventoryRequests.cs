// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Items.Creative.C2S;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;

namespace Carbon.Desktop.Networking.Player.Inventory;

/// <summary>
/// The requests of the bag: select, move, drop, split, sort, destroy, spawn and craft. It checks only what would make a
/// request pointless; the server decides every one of them.
/// </summary>
/// <param name="bag">The bag the requests are about.</param>
/// <param name="items">The item rules in use.</param>
/// <param name="local">The player's traits.</param>
/// <param name="outbox">Says whether a request can go.</param>
/// <param name="commands">Builds and sends the packets.</param>
/// <param name="numbers">The numbers of item requests.</param>
/// <param name="feedback">Where notices go.</param>
internal sealed class InventoryRequests(
    InventoryBag bag,
    SyncedItemCatalog items,
    HeroGrowth local,
    PacketOutbox outbox,
    GameplayCommandSender commands,
    ItemRequestNumbers numbers,
    SessionFeedback feedback) : IBagRequests
{
    private readonly InventoryBag _bag = bag ?? throw new ArgumentNullException(nameof(bag));
    private readonly SyncedItemCatalog _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly HeroGrowth _local = local ?? throw new ArgumentNullException(nameof(local));
    private readonly PacketOutbox _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
    private readonly GameplayCommandSender _commands = commands ?? throw new ArgumentNullException(nameof(commands));
    private readonly ItemRequestNumbers _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));

    /// <inheritdoc/>
    public void SelectHotbarSlot(byte slotIndex)
    {
        if (slotIndex >= PlayerInventoryLayout.HotbarCount)
        {
            return;
        }

        _bag.SelectedSlot = slotIndex;
        if (_outbox.IsUp)
        {
            _ = _commands.SendHotbarSlotAsync(slotIndex);
        }
    }

    /// <inheritdoc/>
    public bool TryMoveInventorySlot(ushort fromSlot, ushort toSlot)
    {
        if (!_outbox.CanSend ||
            fromSlot >= PlayerInventoryLayout.TotalCapacity ||
            toSlot >= PlayerInventoryLayout.TotalCapacity ||
            fromSlot == toSlot)
        {
            return false;
        }

        ushort expectedItemId;
        lock (_bag.Gate)
        {
            ItemSlot src = _bag.Container.GetSlot(fromSlot);
            ItemSlot dst = _bag.Container.GetSlot(toSlot);
            if (src.IsEmpty ||
                !InventorySlotRules.CanAcceptSlotItem(_items.Rules, toSlot, in src) ||
                !InventorySlotRules.CanAcceptSlotItem(_items.Rules, fromSlot, in dst))
            {
                return false;
            }

            expectedItemId = (ushort)src.ItemId;
        }

        _ = _commands.SendMoveInventorySlotAsync(fromSlot, toSlot, expectedItemId, _numbers.Next());
        return true;
    }

    /// <inheritdoc/>
    public bool TryQuickMoveInventorySlot(ushort slotIndex)
    {
        if (!_outbox.CanSend || slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        int dest;
        lock (_bag.Gate)
        {
            dest = InventoryActionPolicy.FindQuickMoveTargetSlot(_items.Rules, _bag.Container.Slots, slotIndex);
        }

        return dest >= 0 && this.TryMoveInventorySlot(slotIndex, (ushort)dest);
    }

    /// <inheritdoc/>
    public bool TryDropInventoryItem(ushort slotIndex, int quantity)
    {
        if (!this.TryHeld(slotIndex, out ushort expectedItemId))
        {
            return false;
        }

        _ = _commands.SendDropInventoryItemAsync(slotIndex, quantity, expectedItemId, _numbers.Next());
        return true;
    }

    /// <inheritdoc/>
    public bool TrySplitInventorySlot(ushort fromSlot, int quantity)
    {
        if (!_outbox.CanSend || fromSlot >= PlayerInventoryLayout.BagLimit)
        {
            return false;
        }

        ushort expectedItemId;
        int target;
        lock (_bag.Gate)
        {
            ItemSlot source = _bag.Container.GetSlot(fromSlot);
            if (source.IsEmpty || !source.IsStackable || quantity <= 0 || quantity >= source.Quantity)
            {
                return false;
            }

            target = InventoryActionPolicy.FindSplitTargetSlot(_bag.Container.Slots, fromSlot);
            expectedItemId = (ushort)source.ItemId;
            if (target < 0)
            {
                _feedback.Notices.Add(HudNotice.Warning(GameText.Get("inventory.split.no_space")));
                return false;
            }
        }

        _ = _commands.SendSplitInventorySlotAsync(fromSlot, (ushort)target, (ushort)quantity, expectedItemId, _numbers.Next());
        return true;
    }

    /// <inheritdoc/>
    public bool TrySortInventory()
    {
        if (!_outbox.CanSend)
        {
            return false;
        }

        _ = _commands.SendSortInventoryAsync(_numbers.Next());
        return true;
    }

    /// <inheritdoc/>
    public bool TryDestroyInventoryItem(ushort slotIndex, int quantity)
    {
        if (!this.TryHeld(slotIndex, out ushort expectedItemId))
        {
            return false;
        }

        _ = _commands.SendDestroyInventoryItemAsync(slotIndex, quantity, expectedItemId, _numbers.Next());
        return true;
    }

    /// <inheritdoc/>
    public bool TryCreativeAdd(ushort itemId, ushort quantity) => this.TryCreative<AddCreativeItem>(p => (p.ItemId, p.Quantity) = (itemId, quantity));

    /// <inheritdoc/>
    public bool TryCreativeSetSlot(ushort itemId, ushort quantity, ushort targetSlot) =>
        this.TryCreative<SetCreativeSlot>(p => (p.ItemId, p.Quantity, p.TargetSlot) = (itemId, quantity, targetSlot));

    /// <inheritdoc/>
    public bool TryCreativeClear() => this.TryCreative<ClearCreativeBackpack>(static _ => { });

    private bool TryCreative<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TPacket>(Action<TPacket> fill)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        if (!_outbox.CanSend || !_local.IsCreative || _outbox.Current is not { } session)
        {
            return false;
        }

        _ = PacketOutbox.SendAsync<TPacket>(session, fill);
        return true;
    }

    /// <inheritdoc/>
    public bool TryCraftRecipe(ushort recipeId, ushort quantity = 1)
    {
        if (!_outbox.CanSend ||
            quantity == 0 ||
            quantity > CraftingLimits.MaxPerRequest ||
            !_items.Rules.Recipes.TryGet(recipeId, out _))
        {
            return false;
        }

        // The materials are the server's to count: it also takes from chests in reach (ADR-123) and says why it refuses.
        _ = _commands.SendCraftItemAsync(recipeId, quantity);
        return true;
    }

    // A request about what a slot holds: it can go, and there is something there to name.
    private bool TryHeld(ushort slotIndex, out ushort itemId)
    {
        itemId = 0;
        if (!_outbox.CanSend || slotIndex >= PlayerInventoryLayout.TotalCapacity)
        {
            return false;
        }

        lock (_bag.Gate)
        {
            ItemSlot slot = _bag.Container.GetSlot(slotIndex);
            itemId = (ushort)slot.ItemId;
            return !slot.IsEmpty;
        }
    }
}
