// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Handlers.Items;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Adventures.Rifts.C2S;
using Carbon.Contracts.Adventures.Rifts.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Handlers.Rift;

/// <summary>Rift packets (ADR-106, ADR-189).</summary>
[PacketHandler("Carbon.Rift")]
public sealed class RiftHandlers
{
    private readonly IWorldRiftService _rift;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="RiftHandlers"/> class.</summary>
    public RiftHandlers(IWorldRiftService rift, ISessionTransportRegistry transports)
    {
        _rift = rift ?? throw new ArgumentNullException(nameof(rift));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x6100</c>. Queries, opens, answers or leaves a rift (ADR-106).</summary>
    [PacketOpcode(AdventureOpCode.RiftCommand)]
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
        RiftStatusSnapshot status = await _rift.SubmitRiftCommandAsync(connectionId, action, npcNetworkId, tier).ConfigureAwait(false);

        using PacketScope<RiftChangedEvent> lease = PacketFactory<RiftChangedEvent>.Acquire();
        RiftChangedEvent reply = lease.Value;
        RiftStatusPackets.Populate(reply, in status);
        await sender.ReplyAsync(reply, ct).ConfigureAwait(false);
    }
}
