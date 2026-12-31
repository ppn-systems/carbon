// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Friends;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.Social.Vault;
using Carbon.Application.Social.Directory;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Application.Social;

/// <summary>What players ask of friends and guilds: it only hands out the use cases.</summary>
internal sealed class SocialRequests(
    IFriendService friends,
    IGuildService guilds,
    IGuildMembershipService membership,
    IGuildApplicationService applications,
    GuildDirectoryRequesting directory,
    IGuildVaultService vault) : ISocialService
{
    public IFriendService Friends => friends;

    public IGuildService Guilds => guilds;

    public IGuildMembershipService Membership => membership;

    public IGuildApplicationService Applications => applications;

    public IGuildVaultService Vault => vault;

    public ValueTask RequestGuildDirectoryAsync(ulong connectionId, string? searchQuery, GuildDirectorySort sort, ushort page) =>
        directory.RequestAsync(connectionId, searchQuery, sort, page);
}
