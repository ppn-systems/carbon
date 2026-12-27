// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Social.Guilds;

namespace Carbon.Desktop.Hud.Social;

/// <summary>What a rank may do with another member or an outsider, asked of <see cref="GuildPermissions"/> as the server does.</summary>
internal readonly record struct GuildMemberRights(bool CanPromote, bool CanDemote, bool CanTransfer, bool CanKick)
{
    /// <summary>Gets whether the last button of the guild page disbands: a leader who is alone only leaves.</summary>
    public static bool Disbands(GuildRank rank, int members) =>
        GuildPermissions.CanDisband(rank) && !GuildPermissions.CanLeave(rank, members);

    /// <summary>
    /// Gets whether the local player is offered to invite <paramref name="playerName"/>: their rank may invite, and the
    /// player carries no guild tag and is not one of their own members.
    /// </summary>
    public static bool MayInvite(SocialSnapshot snapshot, string playerName, string playerTag)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(playerTag);
        if (!snapshot.InGuild || !GuildPermissions.CanInvite(snapshot.MyRank) || playerTag.Length > 0)
        {
            return false;
        }

        for (int i = 0; i < snapshot.Members.Count; i++)
        {
            if (string.Equals(snapshot.Members[i].Name, playerName, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>What <paramref name="mine"/> may do with a member of rank <paramref name="theirs"/>.</summary>
    public static GuildMemberRights Over(GuildRank mine, GuildRank theirs) => new(
        CanPromote: GuildPermissions.CanPromote(mine, theirs),
        CanDemote: GuildPermissions.CanDemote(mine, theirs),
        CanTransfer: GuildPermissions.CanTransferLead(mine),
        CanKick: GuildPermissions.CanKick(mine, theirs));
}
