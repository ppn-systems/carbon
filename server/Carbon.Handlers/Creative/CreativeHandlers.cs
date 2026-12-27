// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.Movement.C2S;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Creative.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Carbon.Abstractions.Session;

namespace Carbon.Handlers.Creative;

/// <summary>Creative mode packets (ADR-078).</summary>
[PacketHandler("Carbon.Creative")]
public sealed class CreativeHandlers
{
    private readonly IConnectionPort<IWorldCreativeService> _creative;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="CreativeHandlers"/> class.</summary>
    public CreativeHandlers(IConnectionPort<IWorldCreativeService> creative, ISessionTransportRegistry transports)
    {
        _creative = creative ?? throw new ArgumentNullException(nameof(creative));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x5020</c>. Spawns, sets, or clears items in Creative Mode (ADR-078).</summary>
    [PacketOpcode(ItemOpCode.CreativeSpawnItem)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(60, 10)]
    public ValueTask HandleCreativeSpawnItemAsync(IPacketContext<CreativeSpawnItem> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, ItemOpCode.CreativeSpawnItem, (connId, req) =>
            _creative.Resolve(connId).SubmitCreativeSpawnItemAsync(connId, req.ItemId, req.Quantity, req.TargetSlot, req.Operation));

    /// <summary>Opcode <c>0x4002</c>. Toggles Creative Mode flight / no-clip locomotion (ADR-078).</summary>
    [PacketOpcode(EntityOpCode.CreativeFlightRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleCreativeFlightRequestAsync(IPacketContext<CreativeFlightRequest> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, EntityOpCode.CreativeFlightRequest, (connId, req) =>
            _creative.Resolve(connId).SubmitCreativeFlightAsync(connId, req.IsFlying));
}
