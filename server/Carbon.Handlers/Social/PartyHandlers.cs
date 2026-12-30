// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.Social.Parties;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Parties.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Social;

/// <summary>Party requests (ADR-101). The rules and every refusal are the party service's; those of a ping, the pings'.</summary>
[PacketHandler("Carbon.Social.Parties")]
public sealed class PartyHandlers
{
    /// <summary>The verbs about a party share one budget (ADR-191 D8).</summary>
    private const string Budget = "social:parties";

    private readonly IPartyService _parties;
    private readonly IPartyPingService _pings;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="PartyHandlers"/> class.</summary>
    /// <param name="parties">Parties.</param>
    /// <param name="pings">Pings of a party.</param>
    /// <param name="transports">Resolves the logical connection of a packet.</param>
    public PartyHandlers(IPartyService parties, IPartyPingService pings, ISessionTransportRegistry transports)
    {
        _parties = parties ?? throw new ArgumentNullException(nameof(parties));
        _pings = pings ?? throw new ArgumentNullException(nameof(pings));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x7084</c>. Invites a player.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.InviteToParty)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public void HandleInviteToParty(IPacketContext<InviteToParty> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _parties.Invite(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TargetName);
    }

    /// <summary>Opcode <c>0x7086</c>. Leaves the party.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.LeaveParty)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public void HandleLeaveParty(IPacketContext<LeaveParty> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _parties.Leave(_transports.ResolveLogicalConnectionId(context.Connection));
    }

    /// <summary>Opcode <c>0x7088</c>. Removes a member.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.KickPartyMember)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public void HandleKickPartyMember(IPacketContext<KickPartyMember> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _parties.Kick(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TargetName);
    }

    /// <summary>Opcode <c>0x708A</c>. Hands over the lead.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.PromotePartyMember)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public void HandlePromotePartyMember(IPacketContext<PromotePartyMember> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _parties.Promote(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TargetName);
    }

    /// <summary>Opcode <c>0x708C</c>. Ends the party.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.DisbandParty)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public void HandleDisbandParty(IPacketContext<DisbandParty> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _parties.Disband(_transports.ResolveLogicalConnectionId(context.Connection));
    }

    /// <summary>Opcode <c>0x7082</c>. Pings a tile for the sender's party; the pings check it.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.PingParty)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public void HandlePingParty(IPacketContext<PingParty> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        PingParty ping = context.Packet;
        _pings.Ping(_transports.ResolveLogicalConnectionId(context.Connection), ping.TileX, ping.TileY, ping.Kind);
    }
}
