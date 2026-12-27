// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Guilds.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Social;

/// <summary>Guild packets (ADR-060, ADR-066). The service checks the sender's rank and answers a refusal with a system notice.</summary>
[PacketHandler("Carbon.Social.Guilds")]
public sealed class GuildHandlers
{
    /// <summary>The verbs about a guild share one budget (ADR-191 D8).</summary>
    private const string Budget = "social:guilds";

    private readonly ISocialService _social;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="GuildHandlers"/> class.</summary>
    /// <param name="social">Friends and guilds.</param>
    /// <param name="transports">Resolves the logical connection of a packet.</param>
    public GuildHandlers(ISocialService social, ISessionTransportRegistry transports)
    {
        _social = social ?? throw new ArgumentNullException(nameof(social));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x70A4</c>. Founds a guild.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.FoundGuild)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleFoundGuildAsync(IPacketContext<FoundGuild> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Guilds.FoundAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.GuildName, context.Packet.GuildTag);
    }

    /// <summary>Opcode <c>0x70A6</c>. Invites a player.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.InviteToGuild)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleInviteToGuildAsync(IPacketContext<InviteToGuild> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Guilds.InviteAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TargetName);
    }

    /// <summary>Opcode <c>0x70B4</c>. Changes the guild notice.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.SetGuildNotice)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleSetGuildNoticeAsync(IPacketContext<SetGuildNotice> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Guilds.SetNoticeAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.Notice);
    }

    /// <summary>Opcode <c>0x70A8</c>. Leaves the guild.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.LeaveGuild)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleLeaveGuildAsync(IPacketContext<LeaveGuild> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Membership.LeaveAsync(_transports.ResolveLogicalConnectionId(context.Connection));
    }

    /// <summary>Opcode <c>0x70AA</c>. Removes a member.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.KickGuildMember)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleKickGuildMemberAsync(IPacketContext<KickGuildMember> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Membership.KickAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TargetName);
    }

    /// <summary>Opcode <c>0x70AC</c>. Makes a member an officer.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.PromoteGuildMember)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandlePromoteGuildMemberAsync(IPacketContext<PromoteGuildMember> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Membership.PromoteAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TargetName);
    }

    /// <summary>Opcode <c>0x70AE</c>. Makes an officer a member.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.DemoteGuildMember)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleDemoteGuildMemberAsync(IPacketContext<DemoteGuildMember> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Membership.DemoteAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TargetName);
    }

    /// <summary>Opcode <c>0x70B0</c>. Hands over the lead.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.HandOverGuildLead)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleHandOverGuildLeadAsync(IPacketContext<HandOverGuildLead> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Membership.HandOverLeadAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TargetName);
    }

    /// <summary>Opcode <c>0x70B2</c>. Closes the guild.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.DisbandGuild)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleDisbandGuildAsync(IPacketContext<DisbandGuild> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Membership.DisbandAsync(_transports.ResolveLogicalConnectionId(context.Connection));
    }

    /// <summary>Opcode <c>0x70B6</c>. Files an application.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.ApplyToGuild)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleApplyToGuildAsync(IPacketContext<ApplyToGuild> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Applications.ApplyAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.GuildTag);
    }

    /// <summary>Opcode <c>0x70B8</c>. Withdraws an application.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.CancelGuildApplication)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleCancelGuildApplicationAsync(IPacketContext<CancelGuildApplication> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Applications.CancelAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.GuildTag);
    }

    /// <summary>Opcode <c>0x70BA</c>. Takes an applicant in.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.AcceptGuildApplication)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleAcceptGuildApplicationAsync(IPacketContext<AcceptGuildApplication> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Applications.AcceptAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TargetName);
    }

    /// <summary>Opcode <c>0x70BC</c>. Turns an applicant down.</summary>
    /// <param name="context">The packet context.</param>
    [PacketOpcode(SocialOpCode.DeclineGuildApplication)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10, PolicyId = Budget)]
    public ValueTask HandleDeclineGuildApplicationAsync(IPacketContext<DeclineGuildApplication> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return _social.Applications.DeclineAsync(_transports.ResolveLogicalConnectionId(context.Connection), context.Packet.TargetName);
    }

    /// <summary>Opcode <c>0x70A2</c>. Queries the ranked guild directory and leaderboard.</summary>
    /// <param name="context">The packet context.</param>
    /// <returns>A task that completes when the response page is queued.</returns>
    [PacketOpcode(SocialOpCode.ListGuilds)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(15, 10)]
    public ValueTask HandleListGuildsAsync(IPacketContext<ListGuilds> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ListGuilds p = context.Packet;
        return _social.RequestGuildDirectoryAsync(_transports.ResolveLogicalConnectionId(context.Connection), p.SearchQuery, p.Sort, p.Page);
    }
}
