// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Treasure.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Treasure;

/// <summary>Treasure hunt packets (ADR-088).</summary>
[PacketHandler("Carbon.Treasure")]
public sealed class TreasureHandlers
{
    private readonly IConnectionPort<IWorldTreasureService> _treasure;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="TreasureHandlers"/> class.</summary>
    public TreasureHandlers(IConnectionPort<IWorldTreasureService> treasure, ISessionTransportRegistry transports)
    {
        _treasure = treasure ?? throw new ArgumentNullException(nameof(treasure));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x60A0</c>. Digs for the treasure or gives the hunt up (ADR-088).</summary>
    [PacketOpcode(AdventureOpCode.TreasureDig)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public ValueTask HandleTreasureDigAsync(IPacketContext<TreasureDig> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, AdventureOpCode.TreasureDig, (connId, req) =>
            _treasure.Resolve(connId).SubmitTreasureActionAsync(connId, req.Action));
}
