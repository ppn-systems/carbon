// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Friends.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Social;

/// <summary>Friend packets (ADR-060). The service answers a refusal with a system notice and limits how often one asks.</summary>
[PacketHandler("Carbon.Social.Friends")]
public sealed class FriendHandlers
{
    /// <summary>The verbs about friends share one budget (ADR-191 D8).</summary>
    private const string Budget = "social:friends";

    private readonly ISocialService _social;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="FriendHandlers"/> class.</summary>
    /// <param name="social">Friends and guilds.</param>
    /// <param name="transports">Resolves the logical connection of a packet.</param>
    public FriendHandlers(ISocialService social, ISessionTransportRegistry transports)
    {
        _social = social ?? throw new ArgumentNullException(nameof(social));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x7062</c>. Asks to be friends.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.RequestFriend)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleRequestFriendAsync(IPacketContext<RequestFriend> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Friends.RequestAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TargetName);
    }

    /// <summary>Opcode <c>0x7064</c>. Removes a friend.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.RemoveFriend)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleRemoveFriendAsync(IPacketContext<RemoveFriend> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Friends.RemoveAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TargetName);
    }
}
