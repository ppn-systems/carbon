// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;

namespace Carbon.Desktop.Hud.Social;

/// <summary>What a rank lets its holder do with the guild and with another member, as the server decides it.</summary>
internal readonly record struct GuildMemberRights(bool CanPromote, bool CanDemote, bool CanTransfer, bool CanKick)
{
    /// <summary>Gets whether <paramref name="rank"/> writes the notice, invites and answers applications.</summary>
    public static bool CanRun(GuildRank rank) => rank >= GuildRank.Officer;

    /// <summary>Gets whether the last button of the guild page disbands: a leader who is alone only leaves.</summary>
    public static bool Disbands(GuildRank rank, int members) => rank == GuildRank.Leader && members > 1;

    /// <summary>What <paramref name="mine"/> may do with a member of rank <paramref name="theirs"/>.</summary>
    public static GuildMemberRights Over(GuildRank mine, GuildRank theirs) => new(
        CanPromote: mine == GuildRank.Leader && theirs == GuildRank.Member,
        CanDemote: mine == GuildRank.Leader && theirs == GuildRank.Officer,
        CanTransfer: mine == GuildRank.Leader,
        CanKick: CanRun(mine) && theirs >= GuildRank.Member && mine > theirs);
}
