// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.Membership.Operations;

namespace Carbon.Application.Social.Membership;

/// <summary>Hands founding and the officers' tasks to their use cases.</summary>
internal sealed class GuildService(GuildFounding founding, GuildInviting inviting, GuildNoticeSetting noticeSetting) : IGuildService
{
    public ValueTask FoundAsync(ulong connectionId, string guildName, string guildTag) => founding.CreateAsync(connectionId, guildName, guildTag);

    public ValueTask InviteAsync(ulong connectionId, string targetName) => inviting.InviteAsync(connectionId, targetName);

    public ValueTask SetNoticeAsync(ulong connectionId, string notice) => noticeSetting.SetAsync(connectionId, notice);
}
