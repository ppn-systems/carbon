// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Presence.C2S;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Crafting.C2S;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Handlers.Session;
using Carbon.Items.Containers;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Handlers.Items;

/// <summary>The bag: reading it, moving what is in it, crafting and picking loot up.</summary>
[PacketHandler("Carbon.Inventory")]
public sealed class InventoryHandlers
{
    private readonly IConnectionPort<IWorldInventoryService> _inventory;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="InventoryHandlers"/> class.</summary>
    public InventoryHandlers(IConnectionPort<IWorldInventoryService> inventory, ISessionTransportRegistry transports)
    {
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x5000</c>. Streams active inventory slots ending in a terminator.</summary>
    [PacketOpcode(ItemOpCode.ListInventory)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleListInventoryAsync(IPacketContext<ListInventory> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while it is suspended (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        List<(ushort SlotIndex, ItemSlot Slot)> snapshot = ListPool<(ushort SlotIndex, ItemSlot Slot)>.Instance.Rent(32);
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        try
        {
            if (_inventory.Resolve(connectionId).TryGetInventorySnapshot(connectionId, snapshot))
            {
                for (int i = 0; i < snapshot.Count; i++)
                {
                    (ushort slotIndex, ItemSlot slot) = snapshot[i];
                    using PacketScope<ListInventoryReply> lease = PacketFactory<ListInventoryReply>.Acquire();
                    ListInventoryReply pkt = lease.Value;
                    pkt.IsEndOfStream = false;
                    pkt.IsTerminator = false;
                    pkt.Slot = new ItemSlotWire
                    {
                        SlotIndex = slotIndex,
                        Stack = new ItemStackWire
                        {
                            ItemId = (ushort)slot.ItemId,
                            Quantity = slot.Quantity,
                            Durability = slot.Durability,
                            UpgradeLevel = slot.UpgradeLevel,
                            EnchantLines = slot.Enchantments.PackedLines,
                            EnchantCount = slot.Enchantments.AppliedCount,
                            Sockets = slot.Sockets.Packed,
                        },
                        FreshnessSeconds = slot.FreshnessSeconds,
                    };
                    await sender.ReplyAsync(pkt, ct).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            ListPool<(ushort SlotIndex, ItemSlot Slot)>.Instance.Return(snapshot, true);
        }

        using PacketScope<ListInventoryReply> termLease = PacketFactory<ListInventoryReply>.Acquire();
        ListInventoryReply terminator = termLease.Value;
        terminator.IsEndOfStream = true;
        terminator.IsTerminator = true;
        terminator.Slot = default;
        await sender.ReplyAsync(terminator, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x5002</c>. Updates the active hotbar tool slot (adjusting tool harvest tier).</summary>
    [PacketOpcode(ItemOpCode.SelectHotbarSlot)]
    [PacketPermission(PermissionLevel.USER)]
    public ValueTask HandleSelectHotbarSlotAsync(IPacketContext<SelectHotbarSlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.SelectHotbarSlot, _inventory, static (inventory, connId, req) =>
            inventory.Resolve(connId).SubmitSelectHotbarSlotAsync(connId, req.SlotIndex));

    /// <summary>Opcode <c>0x5040</c>. Validates and executes a crafting recipe request.</summary>
    [PacketOpcode(ItemOpCode.CraftItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleCraftItemAsync(IPacketContext<CraftItem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.CraftItem, _inventory, static (inventory, connId, req) =>
            inventory.Resolve(connId).SubmitCraftRecipeAsync(connId, req.RecipeId, req.Quantity));

    /// <summary>Opcode <c>0x5004</c>. Moves, swaps, merges, or equips items between slots (<c>0..39</c>).</summary>
    [PacketOpcode(ItemOpCode.MoveInventorySlot)]
    [PacketPermission(PermissionLevel.USER)]
    public ValueTask HandleMoveInventorySlotAsync(IPacketContext<MoveInventorySlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.MoveInventorySlot, _inventory, static (inventory, connId, req) =>
            inventory.Resolve(connId).SubmitMoveInventorySlotAsync(connId, req.FromSlot, req.ToSlot, req.ExpectedItemId));

    /// <summary>Opcode <c>0x5006</c>. Drops an inventory stack onto the ground as pickupable loot.</summary>
    [PacketOpcode(ItemOpCode.DropInventoryItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleDropInventoryItemAsync(IPacketContext<DropInventoryItem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.DropInventoryItem, _inventory, static (inventory, connId, req) =>
            inventory.Resolve(connId).SubmitDropInventoryItemAsync(connId, req.SlotIndex, req.Quantity, req.ExpectedItemId));

    /// <summary>Opcode <c>0x5008</c>. Moves part of a bag stack into another bag slot (ADR-020).</summary>
    [PacketOpcode(ItemOpCode.SplitInventorySlot)]
    [PacketPermission(PermissionLevel.USER)]
    public ValueTask HandleSplitInventorySlotAsync(IPacketContext<SplitInventorySlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.SplitInventorySlot, _inventory, static (inventory, connId, req) =>
            inventory.Resolve(connId).SubmitSplitInventorySlotAsync(connId, req.FromSlot, req.ToSlot, req.Quantity, req.ExpectedItemId));

    /// <summary>Opcode <c>0x500A</c>. Merges and sorts the backpack on the server (ADR-020).</summary>
    [PacketOpcode(ItemOpCode.SortInventory)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleSortInventoryAsync(IPacketContext<SortInventory> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.SortInventory, _inventory, static (inventory, connId, _) =>
            inventory.Resolve(connId).SubmitSortInventoryAsync(connId));

    /// <summary>Opcode <c>0x500C</c>. Destroys items in a slot permanently (ADR-020).</summary>
    [PacketOpcode(ItemOpCode.DestroyInventoryItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleDestroyInventoryItemAsync(IPacketContext<DestroyInventoryItem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.DestroyInventoryItem, _inventory, static (inventory, connId, req) =>
            inventory.Resolve(connId).SubmitDestroyInventoryItemAsync(connId, req.SlotIndex, req.Quantity, req.ExpectedItemId));

    /// <summary>Opcode <c>0x4020</c>. Queues a ground loot pickup attempt.</summary>
    [PacketOpcode(EntityOpCode.PickUpLoot)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandlePickUpLootAsync(IPacketContext<PickUpLoot> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        OpStatus status = _inventory.Resolve(connectionId).EnqueuePickupLoot(connectionId, context.Packet.LootNetworkId);
        return PacketReplies.SendMutationAsync(context, status, EntityOpCode.PickUpLoot);
    }
}
