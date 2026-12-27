// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Farming.C2S;
using Carbon.Handlers.Internal;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Farming;

/// <summary>Farming packets (ADR-103).</summary>
[PacketHandler("Carbon.Farming")]
public sealed class FarmHandlers
{
    private readonly IConnectionPort<IWorldFarmingService> _farming;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="FarmHandlers"/> class.</summary>
    public FarmHandlers(IConnectionPort<IWorldFarmingService> farming, ISessionTransportRegistry transports)
    {
        _farming = farming ?? throw new ArgumentNullException(nameof(farming));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x110D</c>. Plants, waters, harvests or clears a farm plot (ADR-103).</summary>
    [PacketOpcode(MapOpCode.FarmAction)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleFarmActionAsync(IPacketContext<FarmAction> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.FarmAction, (connId, req) =>
            _farming.Resolve(connId).SubmitFarmActionAsync(connId, req.Action, req.TileX, req.TileY));
}
