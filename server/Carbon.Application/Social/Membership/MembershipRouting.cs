// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Social.Membership;

/// <summary>Chooses the use case of a change of membership or rank and runs it in the guild's turn.</summary>
internal sealed class MembershipRouting(
    SocialState state,
    MembershipTurns turns,
    GuildLeaving leaving,
    GuildExpelling expelling,
    GuildRanking ranking,
    GuildLeadHandingOver handingOver,
    GuildDisbanding disbanding)
{
    public ValueTask HandleAsync(ulong connectionId, GuildAction action, string? targetName) =>
        turns.RunAsync(connectionId, action, () => this.ChooseAsync(connectionId, action, targetName));

    private ValueTask ChooseAsync(ulong connectionId, GuildAction action, string? targetName) => action switch
    {
        GuildAction.Leave => leaving.LeaveAsync(connectionId),
        GuildAction.Kick => expelling.KickAsync(connectionId, targetName),
        GuildAction.Promote => ranking.ChangeAsync(connectionId, targetName, promote: true),
        GuildAction.Demote => ranking.ChangeAsync(connectionId, targetName, promote: false),
        GuildAction.TransferLeader => handingOver.HandOverAsync(connectionId, targetName),
        GuildAction.Disband => disbanding.DisbandAsync(connectionId),
        GuildAction.None
        or GuildAction.Create
        or GuildAction.Invite
        or GuildAction.SetNotice
        or GuildAction.Apply
        or GuildAction.CancelApplication
        or GuildAction.AcceptApplication
        or GuildAction.DeclineApplication => state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
        _ => state.RefuseAsync(connectionId, SystemNoticeKind.MessageRejected),
    };
}
