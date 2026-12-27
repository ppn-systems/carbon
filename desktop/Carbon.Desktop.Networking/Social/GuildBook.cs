// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Guilds.S2C;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Player;

namespace Carbon.Desktop.Networking.Social;

/// <summary>Turns what the server says about guilds into the lists the HUD reads.</summary>
internal static class GuildBook
{
    /// <summary>Gets the snapshot with the player's own guild as told, members online first and then by rank.</summary>
    public static SocialSnapshot With(SocialSnapshot snapshot, GuildChangedEvent pkt, GuildMemberEntry[] members) => snapshot with
    {
        GuildName = pkt.Name ?? string.Empty,
        GuildTag = pkt.Tag ?? string.Empty,
        MyRank = pkt.MyRank,
        Members = members,
        CreateCostGold = pkt.CreateCostGold,
        GuildCreatedUnixSeconds = pkt.CreatedUnixSeconds,
        GuildNotice = pkt.Notice ?? string.Empty,
        GuildLeaderboardRank = pkt.LeaderboardRank,
        GuildTotalPower = pkt.TotalPower,
    };

    /// <summary>Gets one page of the ranked guild directory and leaderboard.</summary>
    public static GuildDirectorySnapshot Directory(GuildDirectoryChangedEvent pkt)
    {
        string[] names = pkt.Names ?? [];
        GuildDirectoryEntry[] entries = new GuildDirectoryEntry[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            entries[i] = new GuildDirectoryEntry(
                Column.At(pkt.Ranks, i, (ushort)(i + 1)),
                names[i] ?? string.Empty,
                Column.At(pkt.Tags, i, string.Empty) ?? string.Empty,
                Column.At(pkt.LeaderNames, i, string.Empty) ?? string.Empty,
                Column.At(pkt.MemberCounts, i, (byte)0),
                Column.At(pkt.OnlineCounts, i, (byte)0),
                Column.At(pkt.MaxMembers, i, (byte)SocialLimits.MaxGuildMembers),
                Column.At(pkt.TotalPowers, i, 0UL),
                Column.At(pkt.AveragePowers, i, 0UL),
                Column.At(pkt.CreatedUnixSeconds, i, 0L),
                Column.At(pkt.Notices, i, string.Empty) ?? string.Empty,
                Column.At(pkt.Renowns, i, 0U));
        }

        string[] appliedRaw = pkt.AppliedGuildTags ?? [];
        string[] applied = new string[appliedRaw.Length];
        for (int i = 0; i < appliedRaw.Length; i++)
        {
            applied[i] = appliedRaw[i] ?? string.Empty;
        }

        return new GuildDirectorySnapshot(pkt.Page, pkt.TotalGuilds, pkt.TotalAllGuilds, pkt.Sort, entries, applied);
    }

    /// <summary>Gets the pending join applications pushed to guild officers and the leader.</summary>
    public static GuildApplicationEntry[] Applications(GuildApplicationsChangedEvent pkt)
    {
        string[] names = pkt.ApplicantNames ?? [];
        GuildApplicationEntry[] entries = new GuildApplicationEntry[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            entries[i] = new GuildApplicationEntry(
                names[i] ?? string.Empty,
                HeroVitals.AtLeast(Column.At(pkt.ApplicantPowers, i, 0UL)),
                Column.At(pkt.ApplicantClassIds, i, (byte)255),
                Column.At(pkt.ApplicantOnline, i, (byte)0) != 0,
                Column.At(pkt.AppliedUnixSeconds, i, 0L));
        }

        return entries;
    }

    /// <summary>Gets the members of a pushed guild, those online first and then by rank.</summary>
    public static GuildMemberEntry[] Members(GuildChangedEvent pkt)
    {
        string[] names = pkt.MemberNames ?? [];
        GuildMemberEntry[] members = new GuildMemberEntry[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            members[i] = new GuildMemberEntry(
                names[i] ?? string.Empty,
                (GuildRank)Column.At(pkt.MemberRanks, i, (byte)GuildRank.Member),
                Column.At(pkt.MemberOnline, i, (byte)0) != 0,
                HeroVitals.AtLeast(Column.At(pkt.MemberPowers, i, 0UL)),
                Column.At(pkt.MemberClassIds, i, (byte)255),
                Column.At(pkt.MemberLastOnlineUnixSeconds, i, 0L));
        }

        Array.Sort(members, static (a, b) =>
        {
            int c = b.Online.CompareTo(a.Online);
            c = c != 0 ? c : b.Rank.CompareTo(a.Rank);
            return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });
        return members;
    }
}
