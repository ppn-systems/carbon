// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Guilds;

namespace Carbon.Social.Guilds;

/// <summary>What a guild counts in the directory and on the leaderboard (ADR-066).</summary>
/// <param name="Guild">The guild.</param>
/// <param name="Rank">Place on the leaderboard, from 1; 0 before <see cref="GuildLeaderboard.Rank"/>.</param>
/// <param name="LeaderName">The leader's name, or the first member's when nobody leads.</param>
/// <param name="MemberCount">Members, at most 255.</param>
/// <param name="OnlineCount">Members online now.</param>
/// <param name="TotalPower">The members' power added up, each at least the floor.</param>
/// <param name="AveragePower">The total by member, at least the floor; 0 without members.</param>
public readonly record struct GuildStanding(
    Guild Guild,
    ushort Rank,
    string LeaderName,
    byte MemberCount,
    byte OnlineCount,
    ulong TotalPower,
    ulong AveragePower)
{
    /// <summary>Counts a guild.</summary>
    /// <param name="guild">The guild.</param>
    /// <param name="livePower">The power of a character who is online now, or <see langword="null"/> for one who is not.</param>
    public static GuildStanding Of(Guild guild, Func<Guid, ulong?> livePower)
    {
        ArgumentNullException.ThrowIfNull(guild);
        ArgumentNullException.ThrowIfNull(livePower);
        ulong total = 0UL;
        byte online = 0;
        string leaderName = string.Empty;
        int count = guild.Members.Count;
        for (int i = 0; i < count; i++)
        {
            GuildMember member = guild.Members[i];
            ulong? live = livePower(member.CharacterId);
            if (live is not null)
            {
                online++;
            }

            total += CharacterPower.Shown(live ?? member.Power);
            if (member.Rank == GuildRank.Leader)
            {
                leaderName = member.Name;
            }
        }

        if (leaderName.Length == 0 && count > 0)
        {
            leaderName = guild.Members[0].Name;
        }

        ulong average = count > 0 ? CharacterPower.Shown(total / (ulong)count) : 0UL;
        return new GuildStanding(guild, 0, leaderName, (byte)Math.Min(count, byte.MaxValue), online, total, average);
    }
}
