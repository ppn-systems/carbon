// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Movement.C2S;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Creative.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.World.Environment;

/// <summary>Creative mode packets (ADR-078).</summary>
[PacketHandler("Carbon.Creative")]
public sealed class CreativeHandlers
{
    private const string Budget = "items:creative";

    private readonly IConnectionPort<IWorldCreativeService> _creative;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="CreativeHandlers"/> class.</summary>
    public CreativeHandlers(IConnectionPort<IWorldCreativeService> creative, ISessionTransportRegistry transports)
    {
        _creative = creative ?? throw new ArgumentNullException(nameof(creative));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Takes an item of the catalog into the bag (ADR-078).</summary>
    [PacketOpcode(ItemOpCode.AddCreativeItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(60, 10, PolicyId = Budget)]
    public ValueTask HandleAddCreativeItemAsync(IPacketContext<AddCreativeItem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.AddCreativeItem, _creative, static (creative, connId, req) =>
            creative.Resolve(connId).SubmitCreativeAddAsync(connId, req.ItemId, req.Quantity));

    /// <summary>Sets one slot.</summary>
    [PacketOpcode(ItemOpCode.SetCreativeSlot)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(60, 10, PolicyId = Budget)]
    public ValueTask HandleSetCreativeSlotAsync(IPacketContext<SetCreativeSlot> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.SetCreativeSlot, _creative, static (creative, connId, req) =>
            creative.Resolve(connId).SubmitCreativeSetSlotAsync(connId, req.ItemId, req.Quantity, req.TargetSlot));

    /// <summary>Empties the backpack.</summary>
    [PacketOpcode(ItemOpCode.ClearCreativeBackpack)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(60, 10, PolicyId = Budget)]
    public ValueTask HandleClearCreativeBackpackAsync(IPacketContext<ClearCreativeBackpack> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.ClearCreativeBackpack, _creative, static (creative, connId, _) =>
            creative.Resolve(connId).SubmitCreativeClearAsync(connId));

    /// <summary>Opcode <c>0x4002</c>. Toggles Creative Mode flight / no-clip locomotion (ADR-078).</summary>
    [PacketOpcode(EntityOpCode.SetCreativeFlight)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleSetCreativeFlightAsync(IPacketContext<SetCreativeFlight> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.SetCreativeFlight, _creative, static (creative, connId, req) =>
            creative.Resolve(connId).SubmitCreativeFlightAsync(connId, req.IsFlying));
}
