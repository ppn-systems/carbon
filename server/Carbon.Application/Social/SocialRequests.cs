// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Social.Friends;
using Carbon.Application.Social.Membership;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Application.Social;

/// <summary>What players ask of friends and guilds: it only chooses the use case.</summary>
internal sealed class SocialRequests(
    FriendRouting friends,
    GuildRouting guilds,
    GuildDirectoryRequesting directory,
    Func<ulong, GuildVaultRequest, ValueTask> vault) : ISocialService
{
    public ValueTask FriendAsync(ulong connectionId, FriendAction action, string? targetName) => friends.HandleAsync(connectionId, action, targetName);

    public ValueTask GuildAsync(
        ulong connectionId, GuildAction action, string? targetName, string? guildName = null, string? guildTag = null, string? notice = null) =>
        guilds.HandleAsync(connectionId, action, targetName, guildName, guildTag, notice);

    public ValueTask RequestGuildDirectoryAsync(ulong connectionId, string? searchQuery, GuildDirectorySort sort, ushort page) =>
        directory.RequestAsync(connectionId, searchQuery, sort, page);

    public ValueTask GuildVaultAsync(ulong connectionId, GuildVaultRequest request) => vault(connectionId, request);
}
