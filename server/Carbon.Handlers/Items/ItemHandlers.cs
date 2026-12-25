// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Items.S2C;
using Carbon.Handlers.Internal;
using Carbon.Items.Containers;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Pools;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Handlers.Items;

/// <summary>
/// Packet handlers for inventory inspection, hotbar tool selection, and crafting requests.
/// </summary>
[PacketHandler("Carbon.Items")]
public sealed partial class ItemHandlers
{
    private readonly IWorldInventoryService _world;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="ItemHandlers"/> class.</summary>
    /// <param name="world">World inventory service.</param>
    /// <param name="transports">Session transport registry.</param>
    public ItemHandlers(IWorldInventoryService world, ISessionTransportRegistry transports)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x4001</c>. Streams active inventory slots ending in a terminator.</summary>
    [PacketOpcode(ItemOpCode.InventoryRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleInventoryRequestAsync(IPacketContext<InventoryRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while it is suspended (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        List<(ushort SlotIndex, ItemSlot Slot)> snapshot = ListPool<(ushort SlotIndex, ItemSlot Slot)>.Instance.Rent(32);
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        try
        {
            if (_world.TryGetInventorySnapshot(connectionId, snapshot))
            {
                for (int i = 0; i < snapshot.Count; i++)
                {
                    (ushort slotIndex, ItemSlot slot) = snapshot[i];
                    using PacketScope<InventorySlotItem> lease = PacketFactory<InventorySlotItem>.Acquire();
                    InventorySlotItem pkt = lease.Value;
                    pkt.IsEndOfStream = false;
                    pkt.IsTerminator = false;
                    pkt.SlotIndex = slotIndex;
                    pkt.ItemId = (ushort)slot.ItemId;
                    pkt.Count = slot.Quantity;
                    pkt.Durability = slot.Durability;
                    pkt.UpgradeLevel = slot.UpgradeLevel;
                    pkt.FreshnessSeconds = slot.FreshnessSeconds;
                    pkt.EnchantLines = slot.Enchantments.PackedLines;
                    pkt.EnchantCount = slot.Enchantments.AppliedCount;
                    pkt.Sockets = slot.Sockets.Packed;
                    await sender.ReplyAsync(pkt, ct).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            ListPool<(ushort SlotIndex, ItemSlot Slot)>.Instance.Return(snapshot, true);
        }

        using PacketScope<InventorySlotItem> termLease = PacketFactory<InventorySlotItem>.Acquire();
        InventorySlotItem terminator = termLease.Value;
        terminator.IsEndOfStream = true;
        terminator.IsTerminator = true;
        await sender.ReplyAsync(terminator, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x4002</c>. Updates the active hotbar tool slot (adjusting tool harvest tier).</summary>
    [PacketOpcode(ItemOpCode.SelectHotbarSlot)]
    [PacketPermission(PermissionLevel.USER)]
    public ValueTask HandleSelectHotbarSlotAsync(IPacketContext<SelectHotbarSlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.SelectHotbarSlot, (connId, req) =>
            _world.SubmitSelectHotbarSlotAsync(connId, req.SlotIndex));

    /// <summary>Opcode <c>0x4070</c>. Digs for the treasure or gives the hunt up (ADR-088).</summary>
    [PacketOpcode(ItemOpCode.TreasureDig)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleTreasureDigAsync(IPacketContext<TreasureDig> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.TreasureDig, (connId, req) =>
            _world.SubmitTreasureActionAsync(connId, req.Action));

    /// <summary>Opcode <c>0x408C</c>. Accepts, turns in, tracks or skips the current quest (ADR-107, ADR-121).</summary>
    [PacketOpcode(ItemOpCode.QuestCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleQuestCommandAsync(IPacketContext<QuestCommand> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.QuestCommand, (connId, req) => req.Action switch
        {
            QuestAction.Accept => _world.SubmitQuestAcceptAsync(connId),
            QuestAction.TurnIn => _world.SubmitQuestTurnInAsync(connId, req.NpcNetworkId),
            QuestAction.Track => _world.SubmitQuestTrackAsync(connId, req.Tracked),
            QuestAction.Skip => _world.SubmitQuestSkipAsync(connId),
            _ => ValueTask.FromResult(new WorldMutationOutcome(OpStatus.Invalid, 0)),
        });

    /// <summary>Opcode <c>0x4076</c>. Trades event tokens at the festival keeper (ADR-109).</summary>
    [PacketOpcode(ItemOpCode.SeasonExchange)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleSeasonExchangeAsync(IPacketContext<SeasonExchange> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.SeasonExchange, (connId, req) =>
            _world.SubmitSeasonExchangeAsync(connId, req.KeeperNetworkId, req.ItemId, req.Quantity));

    /// <summary>Opcode <c>0x40F8</c>. Casts the held rod at a water tile (ADR-083).</summary>
    [PacketOpcode(ItemOpCode.FishingCast)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleFishingCastAsync(IPacketContext<FishingCast> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.FishingCast, (connId, req) =>
            _world.SubmitFishingCastAsync(connId, req.TileX, req.TileY));

    /// <summary>Opcode <c>0x40F9</c>. Reels in the running cast (ADR-083).</summary>
    [PacketOpcode(ItemOpCode.FishingReel)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleFishingReelAsync(IPacketContext<FishingReel> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.FishingReel, (connId, _) =>
            _world.SubmitFishingReelAsync(connId));

    /// <summary>Opcode <c>0x4003</c>. Validates and executes a crafting recipe request.</summary>
    [PacketOpcode(ItemOpCode.CraftItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleCraftItemAsync(IPacketContext<CraftItem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.CraftItem, (connId, req) =>
            _world.SubmitCraftRecipeAsync(connId, req.RecipeId, req.Quantity));

    /// <summary>Opcode <c>0x4004</c>. Moves, swaps, merges, or equips items between slots (<c>0..39</c>).</summary>
    [PacketOpcode(ItemOpCode.MoveInventorySlot)]
    [PacketPermission(PermissionLevel.USER)]
    public ValueTask HandleMoveInventorySlotAsync(IPacketContext<MoveInventorySlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.MoveInventorySlot, (connId, req) =>
            _world.SubmitMoveInventorySlotAsync(connId, req.FromSlot, req.ToSlot, req.ExpectedItemId));

    /// <summary>Opcode <c>0x4005</c>. Queues a forge enhancement attempt and answers with <see cref="EnhancementResult"/> (ADR-024).</summary>
    [PacketOpcode(ItemOpCode.UpgradeInventoryItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleUpgradeInventoryItemAsync(IPacketContext<UpgradeInventoryItem> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ushort slotIndex = context.Packet.SlotIndex;
        WorldMutationOutcome outcome = await _world.SubmitUpgradeInventoryItemAsync(
            connectionId,
            slotIndex,
            context.Packet.ProtectionItemId).ConfigureAwait(false);

        // The reply carries the server-rolled outcome (ADR-024); the request only names the slot and the scroll.
        ForgeEnhancementReceipt receipt = outcome.Status == OpStatus.Ok
            ? ForgeEnhancementReceipt.Unpack(outcome.Revision)
            : default;
        using PacketScope<EnhancementResult> lease = PacketFactory<EnhancementResult>.Acquire();
        EnhancementResult reply = lease.Value;
        reply.Status = outcome.Status;
        reply.ItemId = receipt.ItemId;
        reply.Outcome = receipt.Outcome;
        reply.NewLevel = receipt.NewLevel;
        reply.ProtectionConsumed = receipt.ProtectionConsumed;
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x4006</c>. Drops an inventory stack onto the ground as pickupable loot.</summary>
    [PacketOpcode(ItemOpCode.DropInventoryItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleDropInventoryItemAsync(IPacketContext<DropInventoryItem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.DropInventoryItem, (connId, req) =>
            _world.SubmitDropInventoryItemAsync(connId, req.SlotIndex, req.Quantity, req.ExpectedItemId));

    /// <summary>Opcode <c>0x400A</c>. Moves part of a bag stack into another bag slot (ADR-020).</summary>
    [PacketOpcode(ItemOpCode.SplitInventorySlot)]
    [PacketPermission(PermissionLevel.USER)]
    public ValueTask HandleSplitInventorySlotAsync(IPacketContext<SplitInventorySlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.SplitInventorySlot, (connId, req) =>
            _world.SubmitSplitInventorySlotAsync(connId, req.FromSlot, req.ToSlot, req.Quantity, req.ExpectedItemId));

    /// <summary>Opcode <c>0x400B</c>. Merges and sorts the backpack on the server (ADR-020).</summary>
    [PacketOpcode(ItemOpCode.SortInventory)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleSortInventoryAsync(IPacketContext<SortInventory> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.SortInventory, (connId, _) =>
            _world.SubmitSortInventoryAsync(connId));

    /// <summary>Opcode <c>0x400C</c>. Destroys items in a slot permanently (ADR-020).</summary>
    [PacketOpcode(ItemOpCode.DestroyInventoryItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleDestroyInventoryItemAsync(IPacketContext<DestroyInventoryItem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.DestroyInventoryItem, (connId, req) =>
            _world.SubmitDestroyInventoryItemAsync(connId, req.SlotIndex, req.Quantity, req.ExpectedItemId));

    /// <summary>Opcode <c>0x400D</c>. Spawns, sets, or clears items in Creative Mode (ADR-078).</summary>
    [PacketOpcode(ItemOpCode.CreativeSpawnItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(60, 10)]
    public ValueTask HandleCreativeSpawnItemAsync(IPacketContext<CreativeSpawnItem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.CreativeSpawnItem, (connId, req) =>
            _world.SubmitCreativeSpawnItemAsync(connId, req.ItemId, req.Quantity, req.TargetSlot, req.Operation));

    /// <summary>Opcode <c>0x4050</c>. Queues repairing one item for materials and answers with <see cref="RepairItemResult"/> (ADR-028).</summary>
    [PacketOpcode(ItemOpCode.RepairItemRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleRepairItemRequestAsync(IPacketContext<RepairItemRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        RepairItemRequest request = context.Packet;
        ushort slotIndex = request.SlotIndex;
        WorldMutationOutcome outcome = await _world.SubmitRepairItemAsync(
            connectionId,
            slotIndex,
            request.ExpectedItemId,
            request.Steps,
            request.Venue).ConfigureAwait(false);

        RepairReceipt receipt = RepairReceipt.Unpack(outcome.Revision);
        using PacketScope<RepairItemResult> lease = PacketFactory<RepairItemResult>.Acquire();
        RepairItemResult reply = lease.Value;
        reply.Status = outcome.Status;
        reply.Error = outcome.Status == OpStatus.Ok ? RepairError.None : receipt.Error;
        reply.SlotIndex = slotIndex;
        reply.Steps = receipt.Steps;
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x40B8</c>. Queues one Enchanting panel action and answers with <see cref="EnchantItemResult"/> (ADR-052).</summary>
    [PacketOpcode(ItemOpCode.EnchantItemRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleEnchantItemRequestAsync(IPacketContext<EnchantItemRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        EnchantItemRequest request = context.Packet;
        ushort slotIndex = request.SlotIndex;
        EnchantAction action = request.Action;
        WorldMutationOutcome outcome = await _world.SubmitEnchantItemAsync(
            connectionId,
            slotIndex,
            request.ExpectedItemId,
            action,
            request.ScrollItemId,
            request.LineIndex).ConfigureAwait(false);

        // The reply carries the server-rolled line (ADR-052); the request only names the item, the scroll and the line.
        EnchantReceipt receipt = EnchantReceipt.Unpack(outcome.Revision);
        bool ok = outcome.Status == OpStatus.Ok;
        using PacketScope<EnchantItemResult> lease = PacketFactory<EnchantItemResult>.Acquire();
        EnchantItemResult reply = lease.Value;
        reply.Status = outcome.Status;
        reply.Error = ok ? EnchantError.None : receipt.Error == EnchantError.None ? EnchantError.InvalidRequest : receipt.Error;
        reply.SlotIndex = slotIndex;
        reply.Action = action;
        reply.LineIndex = ok ? receipt.LineIndex : (byte)0;
        reply.EnchantId = ok ? receipt.EnchantId : (byte)0;
        reply.Rank = ok ? receipt.Rank : (byte)0;
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x40A4</c>. Queues one socket action and answers with a <c>MutationResult</c> (ADR-093, ADR-099).</summary>
    [PacketOpcode(ItemOpCode.SocketItemRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleSocketItemRequestAsync(IPacketContext<SocketItemRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        SocketItemRequest request = context.Packet;
        WorldMutationOutcome outcome = await _world.SubmitSocketItemAsync(
            connectionId,
            request.Action,
            request.SlotIndex,
            request.SocketIndex,
            request.GemSlotIndex).ConfigureAwait(false);

        await PacketReplies.SendMutationAsync(sender, outcome.Status, ItemOpCode.SocketItemRequest, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x40F0</c>. Queues a <c>1x</c> or <c>10x</c> Lucky Wheel spin and answers with <see cref="LuckyWheelSpinResult"/> (ADR-082).</summary>
    [PacketOpcode(ItemOpCode.LuckyWheelSpinRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleLuckyWheelSpinRequestAsync(IPacketContext<LuckyWheelSpinRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        LuckyWheelSpinRequest request = context.Packet;
        ulong npcNetworkId = request.NpcNetworkId;
        byte spinCount = request.SpinCount;
        LuckyWheelSpinReceipt receipt = await _world.SubmitLuckyWheelSpinAsync(
            connectionId,
            npcNetworkId,
            spinCount).ConfigureAwait(false);

        using PacketScope<LuckyWheelSpinResult> lease = PacketFactory<LuckyWheelSpinResult>.Acquire();
        LuckyWheelSpinResult reply = lease.Value;
        reply.Status = receipt.Status;
        reply.Error = receipt.IsOk
            ? LuckyWheelError.None
            : receipt.Error == LuckyWheelError.None
                ? LuckyWheelError.InvalidRequest
                : receipt.Error;
        reply.SpinCount = receipt.IsOk ? receipt.SpinCount : (byte)0;
        reply.WedgeIndices = receipt.IsOk ? receipt.WedgeIndices : ReadOnlyMemory<byte>.Empty;
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x40D8</c>. Queries, enters, leaves or claims from the challenge tower (ADR-095).</summary>
    [PacketOpcode(ItemOpCode.TowerCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleTowerCommandAsync(IPacketContext<TowerCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        TowerCommand request = context.Packet;
        TowerAction action = request.Action;
        ulong npcNetworkId = request.NpcNetworkId;
        byte floor = request.Floor;
        TowerStatusSnapshot status = await _world.SubmitTowerCommandAsync(connectionId, action, npcNetworkId, floor).ConfigureAwait(false);

        using PacketScope<TowerStatus> lease = PacketFactory<TowerStatus>.Acquire();
        TowerStatus reply = lease.Value;
        TowerStatusPackets.Populate(reply, in status);
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x4084</c>. Queries, opens, answers or leaves a party rift (ADR-106).</summary>
    [PacketOpcode(ItemOpCode.RiftCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleRiftCommandAsync(IPacketContext<RiftCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        RiftCommand request = context.Packet;
        RiftAction action = request.Action;
        ulong npcNetworkId = request.NpcNetworkId;
        byte tier = request.Tier;
        RiftStatusSnapshot status = await _world.SubmitRiftCommandAsync(connectionId, action, npcNetworkId, tier).ConfigureAwait(false);

        using PacketScope<RiftStatus> lease = PacketFactory<RiftStatus>.Acquire();
        RiftStatus reply = lease.Value;
        RiftStatusPackets.Populate(reply, in status);
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }
}
