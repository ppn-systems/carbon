// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Social.Guilds;

/// <summary>The order of the guild leaderboard and of the directory's other sorts (ADR-066).</summary>
public static class GuildLeaderboard
{
    /// <summary>
    /// Puts the standings in leaderboard order and numbers them: more total power first, then more members online, more
    /// members, the older guild, the name.
    /// </summary>
    public static void Rank(List<GuildStanding> standings)
    {
        ArgumentNullException.ThrowIfNull(standings);
        standings.Sort(static (a, b) => Compare(a, b));
        for (int i = 0; i < standings.Count; i++)
        {
            standings[i] = standings[i] with { Rank = (ushort)Math.Min(i + 1, ushort.MaxValue) };
        }
    }

    /// <summary>Reorders ranked standings as a directory sort asks; alike ones stay in leaderboard order.</summary>
    public static void Sort(List<GuildStanding> ranked, GuildDirectorySort sort)
    {
        ArgumentNullException.ThrowIfNull(ranked);
        if (sort != GuildDirectorySort.Rank && ranked.Count > 1)
        {
            ranked.Sort((a, b) => Compare(a, b, sort));
        }
    }

    private static int Compare(in GuildStanding a, in GuildStanding b)
    {
        int cmp = b.TotalPower.CompareTo(a.TotalPower);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = b.OnlineCount.CompareTo(a.OnlineCount);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = b.MemberCount.CompareTo(a.MemberCount);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = a.Guild.CreatedUtc.CompareTo(b.Guild.CreatedUtc);
        return cmp != 0 ? cmp : string.Compare(a.Guild.Name, b.Guild.Name, StringComparison.OrdinalIgnoreCase);
    }

    private static int Compare(in GuildStanding a, in GuildStanding b, GuildDirectorySort sort)
    {
        int cmp = sort switch
        {
            GuildDirectorySort.Members => b.MemberCount.CompareTo(a.MemberCount),
            GuildDirectorySort.Online => b.OnlineCount.CompareTo(a.OnlineCount),
            GuildDirectorySort.Newest => b.Guild.CreatedUtc.CompareTo(a.Guild.CreatedUtc),
            GuildDirectorySort.Rank => 0,
            _ => 0,
        };
        return cmp != 0 ? cmp : a.Rank.CompareTo(b.Rank);
    }
}
