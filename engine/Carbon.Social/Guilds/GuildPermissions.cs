// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Guilds;

namespace Carbon.Social.Guilds;

/// <summary>What each guild rank may do (ADR-060 D4). Pure rules, asked by both sides; the server enforces them.</summary>
public static class GuildPermissions
{
    /// <summary>Gets whether <paramref name="actor"/> may invite players.</summary>
    /// <param name="actor">The acting member's rank.</param>
    /// <returns><see langword="true"/> for the leader and officers.</returns>
    public static bool CanInvite(GuildRank actor) => actor >= GuildRank.Officer;

    /// <summary>Gets whether <paramref name="actor"/> may remove a member of rank <paramref name="target"/>.</summary>
    /// <param name="actor">The acting member's rank.</param>
    /// <param name="target">The removed member's rank.</param>
    /// <returns><see langword="true"/> when the actor is an officer or the leader and outranks the target.</returns>
    public static bool CanKick(GuildRank actor, GuildRank target) =>
        actor >= GuildRank.Officer && target >= GuildRank.Member && actor > target;

    /// <summary>Gets whether <paramref name="actor"/> may promote a member of rank <paramref name="target"/>.</summary>
    /// <param name="actor">The acting member's rank.</param>
    /// <param name="target">The promoted member's rank.</param>
    /// <returns><see langword="true"/> for the leader promoting a plain member.</returns>
    public static bool CanPromote(GuildRank actor, GuildRank target) => actor == GuildRank.Leader && target == GuildRank.Member;

    /// <summary>Gets whether <paramref name="actor"/> may demote a member of rank <paramref name="target"/>.</summary>
    /// <param name="actor">The acting member's rank.</param>
    /// <param name="target">The demoted member's rank.</param>
    /// <returns><see langword="true"/> for the leader demoting an officer.</returns>
    public static bool CanDemote(GuildRank actor, GuildRank target) => actor == GuildRank.Leader && target == GuildRank.Officer;

    /// <summary>Gets whether <paramref name="actor"/> may hand over the lead.</summary>
    /// <param name="actor">The acting member's rank.</param>
    /// <returns><see langword="true"/> for the leader.</returns>
    public static bool CanTransferLead(GuildRank actor) => actor == GuildRank.Leader;

    /// <summary>Gets whether <paramref name="actor"/> may disband the guild.</summary>
    /// <param name="actor">The acting member's rank.</param>
    /// <returns><see langword="true"/> for the leader.</returns>
    public static bool CanDisband(GuildRank actor) => actor == GuildRank.Leader;

    /// <summary>Gets whether a member of rank <paramref name="actor"/> may leave while <paramref name="memberCount"/> members remain.</summary>
    /// <param name="actor">The leaving member's rank.</param>
    /// <param name="memberCount">Members in the guild, the leaver included.</param>
    /// <returns><see langword="false"/> for a leader with other members (hand over the lead or disband first).</returns>
    public static bool CanLeave(GuildRank actor, int memberCount) =>
        actor is GuildRank.Member or GuildRank.Officer || (actor == GuildRank.Leader && memberCount <= 1);

    /// <summary>Gets whether <paramref name="actor"/> may edit the guild notice / MOTD (ADR-066).</summary>
    /// <param name="actor">The acting member's rank.</param>
    /// <returns><see langword="true"/> for the leader and officers.</returns>
    public static bool CanEditNotice(GuildRank actor) => actor >= GuildRank.Officer;

    /// <summary>Gets whether <paramref name="actor"/> may review and accept/decline join applications (ADR-066).</summary>
    /// <param name="actor">The acting member's rank.</param>
    /// <returns><see langword="true"/> for the leader and officers.</returns>
    public static bool CanManageApplications(GuildRank actor) => actor >= GuildRank.Officer;

    /// <summary>Gets whether <paramref name="actor"/> may declare a guild war (ADR-097).</summary>
    /// <param name="actor">The acting member's rank.</param>
    /// <returns><see langword="true"/> for the leader and officers.</returns>
    public static bool CanStartWar(GuildRank actor) => actor >= GuildRank.Officer;

    /// <summary>Gets whether <paramref name="actor"/> is offered a challenge and may accept or decline it (ADR-097).</summary>
    /// <param name="actor">The acting member's rank.</param>
    /// <returns><see langword="true"/> for the leader and officers.</returns>
    public static bool CanAnswerWar(GuildRank actor) => actor >= GuildRank.Officer;

    /// <summary>
    /// Gets whether <paramref name="actor"/> takes from the guild vault without the waiting time and the daily limit
    /// (ADR-085).
    /// </summary>
    /// <param name="actor">The acting member's rank.</param>
    /// <returns><see langword="true"/> for the leader and officers.</returns>
    public static bool CanWithdrawWithoutLimits(GuildRank actor) => actor >= GuildRank.Officer;
}
