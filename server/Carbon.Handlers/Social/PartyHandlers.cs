// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Parties;
using Carbon.Contracts.Social.Parties.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Social;

/// <summary>Party requests (ADR-101). The rules and every refusal are the party service's.</summary>
[PacketHandler("Carbon.Social.Parties")]
public sealed class PartyHandlers
{
    private readonly IPartyService _parties;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="PartyHandlers"/> class.</summary>
    public PartyHandlers(IPartyService parties, ISessionTransportRegistry transports)
    {
        _parties = parties ?? throw new ArgumentNullException(nameof(parties));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x7080</c>. Invites, leaves, removes, promotes or disbands.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.PartyCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public void HandlePartyCommand(IPacketContext<PartyCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        PartyAction action = context.Packet.Action;
        if (action is < PartyAction.Invite or > PartyAction.Disband)
        {
            return;
        }

        _parties.Command(_transports.ResolveLogicalConnectionId(context.Connection), action, context.Packet.TargetName);
    }

    /// <summary>Opcode <c>0x7082</c>. Pings a tile for the sender's party; the service checks it.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.PingParty)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public void HandlePingParty(IPacketContext<PingParty> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        PingParty ping = context.Packet;
        _parties.Ping(_transports.ResolveLogicalConnectionId(context.Connection), ping.TileX, ping.TileY, ping.Kind);
    }
}
