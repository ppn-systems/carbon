// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;
using Carbon.Social.Guilds;

namespace Carbon.Desktop.Hud.Social;

/// <summary>What a rank may do with another member, asked of <see cref="GuildPermissions"/> as the server does.</summary>
internal readonly record struct GuildMemberRights(bool CanPromote, bool CanDemote, bool CanTransfer, bool CanKick)
{
    /// <summary>Gets whether the last button of the guild page disbands: a leader who is alone only leaves.</summary>
    public static bool Disbands(GuildRank rank, int members) =>
        GuildPermissions.CanDisband(rank) && !GuildPermissions.CanLeave(rank, members);

    /// <summary>What <paramref name="mine"/> may do with a member of rank <paramref name="theirs"/>.</summary>
    public static GuildMemberRights Over(GuildRank mine, GuildRank theirs) => new(
        CanPromote: GuildPermissions.CanPromote(mine, theirs),
        CanDemote: GuildPermissions.CanDemote(mine, theirs),
        CanTransfer: GuildPermissions.CanTransferLead(mine),
        CanKick: GuildPermissions.CanKick(mine, theirs));
}
