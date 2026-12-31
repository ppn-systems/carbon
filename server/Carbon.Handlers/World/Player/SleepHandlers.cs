// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Days.C2S;
using Carbon.Handlers.Session;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.World.Player;

/// <summary>Sleeping until dawn (ADR-200).</summary>
[PacketHandler("Carbon.Sleep")]
public sealed class SleepHandlers
{
    private readonly IConnectionPort<IWorldSleepService> _sleep;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="SleepHandlers"/> class.</summary>
    public SleepHandlers(IConnectionPort<IWorldSleepService> sleep, ISessionTransportRegistry transports)
    {
        _sleep = sleep ?? throw new ArgumentNullException(nameof(sleep));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x3100</c>. Asks to sleep until dawn.</summary>
    [PacketOpcode(MapOpCode.SleepUntilDawn)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public ValueTask HandleSleepUntilDawnAsync(IPacketContext<SleepUntilDawn> context) =>
        PacketReplies.ExecuteMutationAsync(context, _transports, MapOpCode.SleepUntilDawn, _sleep, static (sleep, connId, _) =>
            sleep.Resolve(connId).SubmitSleepUntilDawnAsync(connId));
}
