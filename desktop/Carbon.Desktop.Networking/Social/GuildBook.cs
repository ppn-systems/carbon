// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Guilds.S2C;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Networking.Core.Entities;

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
        GuildCreatedUnixSeconds = pkt.CreatedAtUnixMs / 1000L,
        GuildNotice = pkt.Notice ?? string.Empty,
        GuildLeaderboardRank = pkt.LeaderboardRank,
        GuildTotalPower = pkt.TotalPower,
    };

    /// <summary>Gets one page of the ranked guild directory and leaderboard.</summary>
    public static GuildDirectorySnapshot Directory(ListGuildsReply pkt)
    {
        GuildListingWire[] rows = pkt.Guilds ?? [];
        GuildDirectoryEntry[] entries = new GuildDirectoryEntry[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            GuildListingWire row = rows[i];
            entries[i] = new GuildDirectoryEntry(
                row.Rank,
                row.Name ?? string.Empty,
                row.Tag ?? string.Empty,
                row.LeaderName ?? string.Empty,
                row.MemberCount,
                row.OnlineCount,
                row.MaxMembers,
                row.TotalPower,
                row.AveragePower,
                row.CreatedAtUnixMs / 1000L,
                row.Notice ?? string.Empty,
                row.Renown);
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
        GuildApplicantWire[] rows = pkt.Applicants ?? [];
        GuildApplicationEntry[] entries = new GuildApplicationEntry[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            GuildApplicantWire row = rows[i];
            entries[i] = new GuildApplicationEntry(
                row.Name ?? string.Empty,
                HeroVitals.AtLeast(row.Power),
                (byte)row.ClassId,
                row.IsOnline,
                row.AppliedAtUnixMs / 1000L);
        }

        return entries;
    }

    /// <summary>Gets the members of a pushed guild, those online first and then by rank.</summary>
    public static GuildMemberEntry[] Members(GuildChangedEvent pkt)
    {
        GuildMemberWire[] rows = pkt.Members ?? [];
        GuildMemberEntry[] members = new GuildMemberEntry[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            GuildMemberWire row = rows[i];
            members[i] = new GuildMemberEntry(
                row.Name ?? string.Empty,
                row.Rank,
                row.IsOnline,
                HeroVitals.AtLeast(row.Power),
                (byte)row.ClassId,
                row.LastOnlineAtUnixMs / 1000L);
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
