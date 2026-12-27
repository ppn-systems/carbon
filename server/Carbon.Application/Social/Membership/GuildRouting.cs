// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Application.Social.Applications;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Social.Membership;

/// <summary>Chooses the use case of a guild command.</summary>
internal sealed class GuildRouting(
    SocialState state,
    GuildFounding founding,
    GuildInviting inviting,
    GuildNoticeSetting noticeSetting,
    ApplicationRouting applications,
    MembershipRouting membership)
{
    public ValueTask HandleAsync(ulong connectionId, GuildAction action, string? targetName, string? guildName, string? guildTag, string? notice) =>
        action switch
        {
            GuildAction.Create => founding.CreateAsync(connectionId, guildName, guildTag),
            GuildAction.Apply or GuildAction.CancelApplication or GuildAction.AcceptApplication or GuildAction.DeclineApplication =>
                applications.HandleAsync(connectionId, action, targetName, guildTag),
            GuildAction.Invite => inviting.InviteAsync(connectionId, targetName),
            GuildAction.SetNotice => noticeSetting.SetAsync(connectionId, notice),
            GuildAction.Leave
            or GuildAction.Kick
            or GuildAction.Promote
            or GuildAction.Demote
            or GuildAction.TransferLeader
            or GuildAction.Disband => membership.HandleAsync(connectionId, action, targetName),
            GuildAction.None => state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
            _ => state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
        };
}
