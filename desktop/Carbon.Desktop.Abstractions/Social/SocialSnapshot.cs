// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social;

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>
/// The friend list and guild as the server last pushed them (ADR-060), immutable so the UI thread can read it while the
/// network thread builds the next one. Friends are sorted online first, then by name; members online first, then by
/// rank, then by name.
/// </summary>
/// <param name="Revision">Changes whenever anything in the snapshot changes.</param>
/// <param name="Friends">Friends.</param>
/// <param name="GuildName">Guild name; empty when in no guild.</param>
/// <param name="GuildTag">Guild tag; empty when in no guild.</param>
/// <param name="MyRank">The player's rank.</param>
/// <param name="Members">Guild members.</param>
/// <param name="CreateCostGold">Gold it costs to found a guild.</param>
public sealed record SocialSnapshot(
    int Revision,
    IReadOnlyList<FriendEntry> Friends,
    string GuildName,
    string GuildTag,
    GuildRank MyRank,
    IReadOnlyList<GuildMemberEntry> Members,
    uint CreateCostGold)
{
    /// <summary>Gets the empty snapshot (before the server pushed anything).</summary>
    public static SocialSnapshot Empty { get; } = new(0, [], string.Empty, string.Empty, GuildRank.None, [], 0U);

    /// <summary>Gets whether the player is in a guild.</summary>
    public bool InGuild => this.GuildName.Length > 0;

    /// <summary>Gets how many friends are online.</summary>
    public int FriendsOnline
    {
        get
        {
            int count = 0;
            for (int i = 0; i < this.Friends.Count; i++)
            {
                count += this.Friends[i].Online ? 1 : 0;
            }

            return count;
        }
    }

    /// <summary>Gets whether <paramref name="name"/> is a friend.</summary>
    /// <param name="name">Character name.</param>
    /// <returns><see langword="true"/> when on the friend list.</returns>
    public bool IsFriend(string name)
    {
        for (int i = 0; i < this.Friends.Count; i++)
        {
            if (string.Equals(this.Friends[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
