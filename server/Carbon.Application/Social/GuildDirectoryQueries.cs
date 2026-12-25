// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;

namespace Carbon.Application.Social;

/// <summary>
/// Builds ranked guild directory/leaderboard pages and global BXH rank metrics from in-memory guilds under <see cref="SocialState.Gate"/> (ADR-066).
/// </summary>
internal sealed class GuildDirectoryQueries(SocialState state, GuildRegistry registry, GuildApplicationBook applications)
{
    private readonly SocialState _state = state;
    private readonly GuildRegistry _registry = registry;
    private readonly GuildApplicationBook _applications = applications;

    public readonly record struct RankedEntry(
        Guild Guild,
        ushort BxhRank,
        string LeaderName,
        byte MemberCount,
        byte OnlineCount,
        ulong TotalPowers,
        ulong AveragePower);

    public (ushort Rank, ulong TotalPower) ComputeRankAndPowerLocked(Guild target)
    {
        List<RankedEntry> ranked = this.BuildRankedListLocked();
        for (int i = 0; i < ranked.Count; i++)
        {
            if (ranked[i].Guild.Id == target.Id)
            {
                return (ranked[i].BxhRank, ranked[i].TotalPowers);
            }
        }

        ulong power = ComputeTotalPowers(target);
        return (0, power);
    }

    public GuildDirectoryView BuildDirectoryViewLocked(
        SocialMember requester,
        string? searchQuery,
        GuildDirectorySort sort,
        ushort requestedPage)
    {
        string cleanedQuery = CleanSearch(searchQuery);
        List<RankedEntry> allRanked = this.BuildRankedListLocked();
        ushort totalAll = (ushort)Math.Min(allRanked.Count, ushort.MaxValue);

        List<RankedEntry> filtered;
        if (cleanedQuery.Length == 0)
        {
            filtered = allRanked;
        }
        else
        {
            filtered = new List<RankedEntry>(allRanked.Count);
            for (int i = 0; i < allRanked.Count; i++)
            {
                RankedEntry e = allRanked[i];
                if (e.Guild.Name.Contains(cleanedQuery, StringComparison.OrdinalIgnoreCase)
                    || e.Guild.Tag.Contains(cleanedQuery, StringComparison.OrdinalIgnoreCase))
                {
                    filtered.Add(e);
                }
            }
        }

        if (sort != GuildDirectorySort.Rank && filtered.Count > 1)
        {
            filtered.Sort((a, b) => CompareBySort(a, b, sort));
        }

        int pageSize = SocialLimits.GuildDirectoryPageSize;
        int totalMatching = filtered.Count;
        int totalPages = totalMatching == 0 ? 1 : (totalMatching + pageSize - 1) / pageSize;
        int requested = requestedPage;
        ushort clampedPage = (ushort)Math.Clamp(requested, 0, totalPages - 1);
        int start = clampedPage * pageSize;
        int take = Math.Clamp(totalMatching - start, 0, pageSize);

        ushort[] ranks = new ushort[take];
        string[] names = new string[take];
        string[] tags = new string[take];
        string[] leaders = new string[take];
        byte[] memberCounts = new byte[take];
        byte[] onlineCounts = new byte[take];
        byte[] maxMembers = new byte[take];
        ulong[] totalPowers = new ulong[take];
        ulong[] avgPowers = new ulong[take];
        long[] createdUnix = new long[take];
        string[] notices = new string[take];
        uint[] renowns = new uint[take];

        for (int i = 0; i < take; i++)
        {
            RankedEntry e = filtered[start + i];
            ranks[i] = e.BxhRank;
            names[i] = e.Guild.Name;
            tags[i] = e.Guild.Tag;
            leaders[i] = e.LeaderName;
            memberCounts[i] = e.MemberCount;
            onlineCounts[i] = e.OnlineCount;
            maxMembers[i] = SocialLimits.MaxGuildMembers;
            totalPowers[i] = e.TotalPowers;
            avgPowers[i] = e.AveragePower;
            createdUnix[i] = e.Guild.CreatedUtc.ToUnixTimeSeconds();
            notices[i] = e.Guild.Notice;
            renowns[i] = (uint)Math.Max(0, e.Guild.Renown);
        }

        string[] appliedTags = this.CollectAppliedTagsLocked(requester.CharacterId);
        return new GuildDirectoryView(
            clampedPage,
            (ushort)Math.Min(totalMatching, ushort.MaxValue),
            totalAll,
            sort,
            ranks,
            names,
            tags,
            leaders,
            memberCounts,
            onlineCounts,
            maxMembers,
            totalPowers,
            avgPowers,
            createdUnix,
            notices,
            appliedTags,
            renowns);
    }

    private string[] CollectAppliedTagsLocked(Guid characterId)
    {
        IReadOnlySet<Guid>? guildIds = _applications.GuildsAppliedTo(characterId);
        if (guildIds is null || guildIds.Count == 0)
        {
            return [];
        }

        List<string> tags = new(guildIds.Count);
        foreach (Guid guildId in guildIds)
        {
            if (_registry.TryGetLocked(guildId, out Guild guild))
            {
                tags.Add(guild.Tag);
            }
        }

        tags.Sort(StringComparer.Ordinal);
        return [.. tags];
    }

    private List<RankedEntry> BuildRankedListLocked()
    {
        List<RankedEntry> list = new(_registry.AllLocked.Count);
        foreach (Guild guild in _registry.AllLocked)
        {
            ulong totalPower = 0UL;
            byte online = 0;
            string leaderName = string.Empty;
            int count = guild.Members.Count;
            for (int i = 0; i < count; i++)
            {
                GuildMemberRecord m = guild.Members[i];
                ulong effectivePower = m.Power;
                if (_state.ById.TryGetValue(m.CharacterId, out SocialMember? onlineMember))
                {
                    online++;
                    effectivePower = onlineMember.Power;
                }

                totalPower += Math.Max(100UL, effectivePower);
                if (m.Rank == GuildRank.Leader)
                {
                    leaderName = m.Name;
                }
            }

            if (leaderName.Length == 0 && count > 0)
            {
                leaderName = guild.Members[0].Name;
            }

            byte memberCount = (byte)Math.Min(count, byte.MaxValue);
            ulong avg = count > 0 ? Math.Max(100UL, totalPower / (ulong)count) : 0UL;
            list.Add(new RankedEntry(guild, 0, leaderName, memberCount, online, totalPower, avg));
        }

        list.Sort(static (a, b) => CompareByLeaderboard(a, b));
        for (int i = 0; i < list.Count; i++)
        {
            list[i] = list[i] with { BxhRank = (ushort)Math.Min(i + 1, ushort.MaxValue) };
        }

        return list;
    }

    private static ulong ComputeTotalPowers(Guild guild)
    {
        ulong total = 0UL;
        for (int i = 0; i < guild.Members.Count; i++)
        {
            total += Math.Max(100UL, guild.Members[i].Power);
        }

        return total;
    }

    private static int CompareByLeaderboard(in RankedEntry a, in RankedEntry b)
    {
        int cmp = b.TotalPowers.CompareTo(a.TotalPowers);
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
        if (cmp != 0)
        {
            return cmp;
        }

        return string.Compare(a.Guild.Name, b.Guild.Name, StringComparison.OrdinalIgnoreCase);
    }

    private static int CompareBySort(in RankedEntry a, in RankedEntry b, GuildDirectorySort sort)
    {
        int cmp = sort switch
        {
            GuildDirectorySort.Members => b.MemberCount.CompareTo(a.MemberCount),
            GuildDirectorySort.Online => b.OnlineCount.CompareTo(a.OnlineCount),
            GuildDirectorySort.Newest => b.Guild.CreatedUtc.CompareTo(a.Guild.CreatedUtc),
            GuildDirectorySort.Rank => a.BxhRank.CompareTo(b.BxhRank),
            _ => a.BxhRank.CompareTo(b.BxhRank),
        };
        return cmp != 0 ? cmp : a.BxhRank.CompareTo(b.BxhRank);
    }

    internal static string CleanSearch(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string trimmed = raw.Trim();
        return trimmed.Length > SocialLimits.MaxGuildSearchLength ? trimmed[..SocialLimits.MaxGuildSearchLength] : trimmed;
    }
}
