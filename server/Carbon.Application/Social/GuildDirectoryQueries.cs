// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social;

/// <summary>
/// Builds ranked guild directory/leaderboard pages and global BXH rank metrics from in-memory guilds under <see cref="SocialState.Gate"/> (ADR-066).
/// </summary>
internal sealed class GuildDirectoryQueries(SocialState state, GuildRegistry registry, GuildApplicationBook applications)
{
    private readonly SocialState _state = state;
    private readonly GuildRegistry _registry = registry;
    private readonly GuildApplicationBook _applications = applications;

    public (ushort Rank, ulong TotalPower) ComputeRankAndPowerLocked(Guild target)
    {
        List<GuildStanding> ranked = this.BuildRankedListLocked();
        for (int i = 0; i < ranked.Count; i++)
        {
            if (ranked[i].Guild.Id == target.Id)
            {
                return (ranked[i].Rank, ranked[i].TotalPower);
            }
        }

        return (0, GuildStanding.Of(target, static _ => null).TotalPower);
    }

    public GuildDirectoryView BuildDirectoryViewLocked(
        SocialMember requester,
        string? searchQuery,
        GuildDirectorySort sort,
        ushort requestedPage)
    {
        string cleanedQuery = CleanSearch(searchQuery);
        List<GuildStanding> allRanked = this.BuildRankedListLocked();
        ushort totalAll = (ushort)Math.Min(allRanked.Count, ushort.MaxValue);

        List<GuildStanding> filtered;
        if (cleanedQuery.Length == 0)
        {
            filtered = allRanked;
        }
        else
        {
            filtered = new List<GuildStanding>(allRanked.Count);
            for (int i = 0; i < allRanked.Count; i++)
            {
                GuildStanding e = allRanked[i];
                if (e.Guild.Name.Contains(cleanedQuery, StringComparison.OrdinalIgnoreCase)
                    || e.Guild.Tag.Contains(cleanedQuery, StringComparison.OrdinalIgnoreCase))
                {
                    filtered.Add(e);
                }
            }
        }

        GuildLeaderboard.Sort(filtered, sort);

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
            GuildStanding e = filtered[start + i];
            ranks[i] = e.Rank;
            names[i] = e.Guild.Name;
            tags[i] = e.Guild.Tag;
            leaders[i] = e.LeaderName;
            memberCounts[i] = e.MemberCount;
            onlineCounts[i] = e.OnlineCount;
            maxMembers[i] = SocialLimits.MaxGuildMembers;
            totalPowers[i] = e.TotalPower;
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

    private List<GuildStanding> BuildRankedListLocked()
    {
        List<GuildStanding> list = new(_registry.AllLocked.Count);
        foreach (Guild guild in _registry.AllLocked)
        {
            list.Add(GuildStanding.Of(guild, this.LivePowerLocked));
        }

        GuildLeaderboard.Rank(list);
        return list;
    }

    private ulong? LivePowerLocked(Guid characterId) =>
        _state.ById.TryGetValue(characterId, out SocialMember? online) ? online.Power : null;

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
