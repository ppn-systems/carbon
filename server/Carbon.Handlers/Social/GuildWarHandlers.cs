// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World.Activities;
using Carbon.Combat.War;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.GuildWars.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Social;

/// <summary>Guild war packets (ADR-097).</summary>
[PacketHandler("Carbon.Social.GuildWars")]
public sealed class GuildWarHandlers
{
    /// <summary>The verbs about a guild war share one budget (ADR-191 D8).</summary>
    private const string Budget = "social:guild-wars";

    private readonly IWorldGuildWarService? _wars;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="GuildWarHandlers"/> class.</summary>
    /// <param name="transports">Resolves the logical connection of a packet.</param>
    /// <param name="wars">Guild wars (ADR-097); without a battlefield the requests are ignored.</param>
    public GuildWarHandlers(ISessionTransportRegistry transports, IWorldGuildWarService? wars = null)
    {
        _wars = wars;
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x7102</c>. Challenges a guild.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.ChallengeGuild)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleChallengeGuildAsync(IPacketContext<ChallengeGuild> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Every refusal of the war rules goes out as a GuildWarChangedEvent.
        return this.SubmitAsync(_transports.ResolveLogicalConnectionId(context.Connection), GuildWarAction.Challenge, context.Packet.TargetTag);
    }

    /// <summary>Opcode <c>0x7104</c>. Accepts a challenge.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.AcceptGuildWar)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleAcceptGuildWarAsync(IPacketContext<AcceptGuildWar> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Every refusal of the war rules goes out as a GuildWarChangedEvent.
        return this.SubmitAsync(_transports.ResolveLogicalConnectionId(context.Connection), GuildWarAction.Accept, string.Empty);
    }

    /// <summary>Opcode <c>0x7106</c>. Declines or withdraws a challenge.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.DeclineGuildWar)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleDeclineGuildWarAsync(IPacketContext<DeclineGuildWar> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Every refusal of the war rules goes out as a GuildWarChangedEvent.
        return this.SubmitAsync(_transports.ResolveLogicalConnectionId(context.Connection), GuildWarAction.Decline, string.Empty);
    }

    /// <summary>Opcode <c>0x7108</c>. Signs up to fight.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.SignUpForGuildWar)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleSignUpForGuildWarAsync(IPacketContext<SignUpForGuildWar> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Every refusal of the war rules goes out as a GuildWarChangedEvent.
        return this.SubmitAsync(_transports.ResolveLogicalConnectionId(context.Connection), GuildWarAction.SignUp, string.Empty);
    }

    /// <summary>Opcode <c>0x710A</c>. Leaves the list or the war.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.LeaveGuildWar)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5, PolicyId = Budget)]
    public ValueTask HandleLeaveGuildWarAsync(IPacketContext<LeaveGuildWar> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Every refusal of the war rules goes out as a GuildWarChangedEvent.
        return this.SubmitAsync(_transports.ResolveLogicalConnectionId(context.Connection), GuildWarAction.Leave, string.Empty);
    }

    private async ValueTask SubmitAsync(ulong connectionId, GuildWarAction action, string tag)
    {
        if (_wars is not null)
        {
            _ = await _wars.SubmitGuildWarCommandAsync(connectionId, action, tag).ConfigureAwait(false);
        }
    }
}
