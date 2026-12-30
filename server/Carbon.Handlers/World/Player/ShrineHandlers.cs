// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Shrines.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.World.Player;

/// <summary>Shrine packets (ADR-126).</summary>
[PacketHandler("Carbon.Shrines")]
public sealed class ShrineHandlers
{
    private readonly IConnectionPort<IWorldShrineService> _shrines;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="ShrineHandlers"/> class.</summary>
    public ShrineHandlers(IConnectionPort<IWorldShrineService> shrines, ISessionTransportRegistry transports)
    {
        _shrines = shrines ?? throw new ArgumentNullException(nameof(shrines));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x30C0</c>. Starts a prayer at a shrine within reach (ADR-126).</summary>
    [PacketOpcode(MapOpCode.PrayAtShrine)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public ValueTask HandlePrayAtShrineAsync(IPacketContext<PrayAtShrine> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.PrayAtShrine, _shrines, static (shrines, connId, req) =>
            shrines.Resolve(connId).SubmitShrinePrayAsync(connId, req.TileX, req.TileY));
}
