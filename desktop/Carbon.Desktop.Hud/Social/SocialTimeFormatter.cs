// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Social;

/// <summary>
/// Formats character classes, guild ranks, creation dates, and offline relative timestamps for the Social modal (ADR-066).
/// </summary>
internal static class SocialTimeFormatter
{
    // Buckets below HourBuckets count minutes; the next ranges count hours and days.
    private const long HourBuckets = 100L;
    private const long DayBuckets = 1_000L;

    public static string ClassName(byte classId) => (HeroArchetypeClass)classId switch
    {
        HeroArchetypeClass.Vanguard => GameText.Get("social.class.vanguard"),
        HeroArchetypeClass.Ranger => GameText.Get("social.class.ranger"),
        HeroArchetypeClass.Arcanist => GameText.Get("social.class.arcanist"),
        HeroArchetypeClass.None or _ => GameText.Get("social.class.unknown"),
    };

    public static string LevelAndClass(ulong power, byte classId)
    {
        string pw = GameText.Format("hud.power_short", new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(power)));
        HeroArchetypeClass archetype = (HeroArchetypeClass)classId;
        return archetype is HeroArchetypeClass.Vanguard or HeroArchetypeClass.Ranger or HeroArchetypeClass.Arcanist
            ? $"{pw} · {ClassName(classId)}"
            : pw;
    }

    public static string RankName(GuildRank rank) => rank switch
    {
        GuildRank.Leader => GameText.Get("social.rank.leader"),
        GuildRank.Officer => GameText.Get("social.rank.officer"),
        GuildRank.Member => GameText.Get("social.rank.member"),
        GuildRank.None or _ => string.Empty,
    };

    public static string FormatLastOnline(long lastOnlineUnixSeconds, DateTimeOffset nowUtc) =>
        FormatBucket(LastOnlineBucket(lastOnlineUnixSeconds, nowUtc));

    /// <summary>
    /// Writes a <see cref="LastOnlineBucket"/>. A cache keyed by the bucket needs nothing else, so it captures nothing.
    /// </summary>
    public static string FormatBucket(long bucket) => bucket switch
    {
        < 0L => GameText.Get("social.offline"),
        0L => GameText.Get("social.last_online.just_now"),
        < HourBuckets => GameText.Format("social.last_online.minutes", new TextArg("count", bucket)),
        < DayBuckets => GameText.Format("social.last_online.hours", new TextArg("count", bucket - HourBuckets)),
        _ => GameText.Format("social.last_online.days", new TextArg("count", bucket - DayBuckets)),
    };

    /// <summary>
    /// Returns a coarse monotonic bucket key matching the unit displayed by <see cref="FormatLastOnline"/> so UI caches
    /// reformat only when the displayed minute/hour/day string changes.
    /// </summary>
    public static long LastOnlineBucket(long lastOnlineUnixSeconds, DateTimeOffset nowUtc)
    {
        if (lastOnlineUnixSeconds <= 0L)
        {
            return -1L;
        }

        long deltaSeconds = Math.Max(0L, nowUtc.ToUnixTimeSeconds() - lastOnlineUnixSeconds);
        if (deltaSeconds < 60L)
        {
            return 0L;
        }

        long minutes = deltaSeconds / 60L;
        if (minutes < 60L)
        {
            return minutes;
        }

        long hours = minutes / 60L;
        if (hours < 24L)
        {
            return HourBuckets + hours;
        }

        return DayBuckets + (hours / 24L);
    }

    public static string FormatFoundedDate(long createdUnixSeconds)
    {
        if (createdUnixSeconds <= 0L)
        {
            return "-";
        }

        DateTimeOffset dt = DateTimeOffset.FromUnixTimeSeconds(createdUnixSeconds).ToLocalTime();
        return dt.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }
}
