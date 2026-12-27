// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Social.Membership;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Application.Social;

/// <summary>What players ask of friends and guilds: it only hands out the use cases.</summary>
internal sealed class SocialRequests(
    IFriendService friends,
    IGuildService guilds,
    IGuildMembershipService membership,
    IGuildApplicationService applications,
    GuildDirectoryRequesting directory,
    Func<ulong, GuildVaultRequest, ValueTask> vault) : ISocialService
{
    public IFriendService Friends => friends;

    public IGuildService Guilds => guilds;

    public IGuildMembershipService Membership => membership;

    public IGuildApplicationService Applications => applications;

    public ValueTask RequestGuildDirectoryAsync(ulong connectionId, string? searchQuery, GuildDirectorySort sort, ushort page) =>
        directory.RequestAsync(connectionId, searchQuery, sort, page);

    public ValueTask GuildVaultAsync(ulong connectionId, GuildVaultRequest request) => vault(connectionId, request);
}
