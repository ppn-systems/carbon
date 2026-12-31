// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.Social.Membership.Operations;

namespace Carbon.Application.Social.Membership;

/// <summary>Runs each change of membership or rank in the guild's turn.</summary>
internal sealed class GuildMembershipService(
    MembershipTurns turns,
    GuildLeaving leaving,
    GuildExpelling expelling,
    GuildRanking ranking,
    GuildLeadHandingOver handingOver,
    GuildDisbanding disbanding) : IGuildMembershipService
{
    public ValueTask LeaveAsync(ulong connectionId) =>
        turns.RunAsync(connectionId, MembershipChange.Leave, () => leaving.LeaveAsync(connectionId));

    public ValueTask KickAsync(ulong connectionId, string targetName) =>
        turns.RunAsync(connectionId, MembershipChange.Other, () => expelling.KickAsync(connectionId, targetName));

    public ValueTask PromoteAsync(ulong connectionId, string targetName) =>
        turns.RunAsync(connectionId, MembershipChange.Other, () => ranking.ChangeAsync(connectionId, targetName, promote: true));

    public ValueTask DemoteAsync(ulong connectionId, string targetName) =>
        turns.RunAsync(connectionId, MembershipChange.Other, () => ranking.ChangeAsync(connectionId, targetName, promote: false));

    public ValueTask HandOverLeadAsync(ulong connectionId, string targetName) =>
        turns.RunAsync(connectionId, MembershipChange.Other, () => handingOver.HandOverAsync(connectionId, targetName));

    public ValueTask DisbandAsync(ulong connectionId) =>
        turns.RunAsync(connectionId, MembershipChange.Disband, () => disbanding.DisbandAsync(connectionId));
}
