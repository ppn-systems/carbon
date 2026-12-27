// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Friends.C2S;
using Carbon.Contracts.Social.GuildVault.C2S;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.GuildWars.C2S;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Guilds.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Carbon.Abstractions.Session;

namespace Carbon.Handlers.Social;

/// <summary>
/// Friend and guild packets (ADR-060). The handlers only hand the packet to <see cref="ISocialService"/>, which answers
/// refusals with system notices; the packet-level rate limits are a coarse flood guard above the service's own limit on
/// requests and invites.
/// </summary>
[PacketHandler("Carbon.Social.FriendsAndGuilds")]
public sealed class SocialHandlers
{
    private readonly IWorldGuildWarService? _wars;
    private readonly ISocialService _social;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="SocialHandlers"/> class.</summary>
    /// <param name="social">Friends and guilds.</param>
    /// <param name="transports">Resolves the logical connection of a packet.</param>
    /// <param name="wars">Guild wars (ADR-097); without a battlefield the requests are ignored.</param>
    public SocialHandlers(ISocialService social, ISessionTransportRegistry transports, IWorldGuildWarService? wars = null)
    {
        _wars = wars;
        _social = social ?? throw new ArgumentNullException(nameof(social));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x7060</c>. Sends a friend request or removes a friend.</summary>
    /// <param name="context">The packet context.</param>
    /// <returns>A task that completes when the command was applied or refused.</returns>
    [PacketOpcode(SocialOpCode.FriendCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10)]
    public async ValueTask HandleFriendCommandAsync(IPacketContext<FriendCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while suspended (audit TS-4).
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        FriendAction action = context.Packet.Action;
        string targetName = context.Packet.TargetName;
        await _social.FriendAsync(connectionId, action, targetName).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x70A0</c>. Runs a guild command.</summary>
    /// <param name="context">The packet context.</param>
    /// <returns>A task that completes when the command was applied or refused.</returns>
    [PacketOpcode(SocialOpCode.GuildCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10)]
    public async ValueTask HandleGuildCommandAsync(IPacketContext<GuildCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        GuildCommand p = context.Packet;
        GuildAction action = p.Action;
        string targetName = p.TargetName;
        string guildName = p.GuildName;
        string guildTag = p.GuildTag;
        string notice = p.Notice;
        await _social.GuildAsync(connectionId, action, targetName, guildName, guildTag, notice).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x70A2</c>. Queries the ranked guild directory and leaderboard.</summary>
    /// <param name="context">The packet context.</param>
    /// <returns>A task that completes when the response page is queued.</returns>
    [PacketOpcode(SocialOpCode.GuildDirectoryRequest)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(15, 10)]
    public async ValueTask HandleGuildDirectoryRequestAsync(IPacketContext<GuildDirectoryRequest> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        GuildDirectoryRequest p = context.Packet;
        string searchQuery = p.SearchQuery;
        GuildDirectorySort sort = p.Sort;
        ushort page = p.Page;
        await _social.RequestGuildDirectoryAsync(connectionId, searchQuery, sort, page).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x70E0</c>. Runs a guild vault command; the reply follows once its outcome is saved.</summary>
    /// <param name="context">The packet context.</param>
    /// <returns>A task that completes when the reply is queued.</returns>
    [PacketOpcode(SocialOpCode.GuildVaultCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10)]
    public async ValueTask HandleGuildVaultCommandAsync(IPacketContext<GuildVaultCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        GuildVaultCommand p = context.Packet;
        GuildVaultRequest request = new(p.Action, p.VaultSlot, p.BagSlot, p.Quantity, p.ExpectedItemId, p.Gold);
        await _social.GuildVaultAsync(connectionId, request).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x7100</c>. Challenges, answers, signs up for or leaves a guild war (ADR-097).</summary>
    /// <param name="context">The packet context.</param>
    /// <returns>A task that completes when the request was applied or refused.</returns>
    [PacketOpcode(SocialOpCode.GuildWarCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleGuildWarCommandAsync(IPacketContext<GuildWarCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        GuildWarAction action = context.Packet.Action;
        string tag = context.Packet.TargetTag;
        if (_wars is null || action is < GuildWarAction.Challenge or > GuildWarAction.Leave || tag is null || tag.Length > SocialLimits.MaxGuildSearchLength)
        {
            return;
        }

        // Every refusal of the war rules goes out as a GuildWarStatus.
        _ = await _wars.SubmitGuildWarCommandAsync(connectionId, action, tag).ConfigureAwait(false);
    }
}
