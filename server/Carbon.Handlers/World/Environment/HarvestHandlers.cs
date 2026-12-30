// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Harvesting.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.World.Environment;

/// <summary>Prop harvesting packets.</summary>
[PacketHandler("Carbon.Harvest")]
public sealed class HarvestHandlers
{
    private readonly IConnectionPort<IWorldHarvestService> _harvest;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="HarvestHandlers"/> class.</summary>
    public HarvestHandlers(IConnectionPort<IWorldHarvestService> harvest, ISessionTransportRegistry transports)
    {
        _harvest = harvest ?? throw new ArgumentNullException(nameof(harvest));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x3060</c>. Applies tool-tiered harvesting damage to a natural prop within range.</summary>
    [PacketOpcode(MapOpCode.HarvestProp)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleHarvestPropAsync(IPacketContext<HarvestProp> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.HarvestProp, _harvest, static (harvest, connId, req) =>
            harvest.Resolve(connId).SubmitHarvestPropAsync(connId, req.TileX, req.TileY));
}
