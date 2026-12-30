// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Adventures.Rifts.C2S;
using Carbon.Contracts.Adventures.Rifts.S2C;
using Carbon.Handlers.Items;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;

namespace Carbon.Handlers.Rift;

/// <summary>Rift packets (ADR-106, ADR-189).</summary>
[PacketHandler("Carbon.Rift")]
public sealed class RiftHandlers
{
    private const string Budget = "adventures:rifts";

    private readonly IWorldRiftService _rift;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="RiftHandlers"/> class.</summary>
    public RiftHandlers(IWorldRiftService rift, ISessionTransportRegistry transports)
    {
        _rift = rift ?? throw new ArgumentNullException(nameof(rift));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Answers with the record and offer (ADR-106).</summary>
    [PacketOpcode(AdventureOpCode.ViewRift)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleViewRiftAsync(IPacketContext<ViewRift> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return ReplyAsync(context.Sender, _rift.ViewRiftAsync(connectionId, context.Packet.NpcNetworkId), context.CancellationToken);
    }

    /// <summary>Offers the party a rift.</summary>
    [PacketOpcode(AdventureOpCode.OpenRift)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleOpenRiftAsync(IPacketContext<OpenRift> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return ReplyAsync(context.Sender, _rift.OpenRiftAsync(connectionId, context.Packet.NpcNetworkId, context.Packet.Tier), context.CancellationToken);
    }

    /// <summary>Accepts or declines the offer.</summary>
    [PacketOpcode(AdventureOpCode.AnswerRift)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleAnswerRiftAsync(IPacketContext<AnswerRift> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return ReplyAsync(context.Sender, _rift.AnswerRiftAsync(connectionId, context.Packet.Accept), context.CancellationToken);
    }

    /// <summary>Leaves the rift.</summary>
    [PacketOpcode(AdventureOpCode.LeaveRift)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(5, 5, PolicyId = Budget)]
    [PacketTimeout(5_000)]
    public ValueTask HandleLeaveRiftAsync(IPacketContext<LeaveRift> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return ReplyAsync(context.Sender, _rift.LeaveRiftAsync(connectionId), context.CancellationToken);
    }

    private static async ValueTask ReplyAsync(IPacketSender sender, ValueTask<RiftStatusSnapshot> asked, CancellationToken ct)
    {
        RiftStatusSnapshot status = await asked.ConfigureAwait(false);
        using PacketScope<RiftChangedEvent> lease = PacketFactory<RiftChangedEvent>.Acquire();
        RiftStatusPackets.Populate(lease.Value, in status);
        await sender.ReplyAsync(lease.Value, ct).ConfigureAwait(false);
    }
}
