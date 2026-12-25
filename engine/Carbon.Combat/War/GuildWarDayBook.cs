// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Combat.War;

/// <summary>The wars of the current UTC day, for the daily limits on renown.</summary>
public sealed class GuildWarDayBook
{
    private const long DayMs = 86_400_000L;

    private readonly List<GuildWarDayEntry> _entries = new(16);

    /// <summary>Gets the first millisecond of the UTC day of a moment.</summary>
    public static long DayStartUnixMs(long unixMs) => unixMs - (unixMs % DayMs);

    /// <summary>Writes down a war.</summary>
    public void Add(in GuildWarDayEntry entry) => _entries.Add(entry);

    /// <summary>Forgets earlier days and reads what today still allows two guilds.</summary>
    public GuildWarDayTally Tally(Guid first, Guid second, long nowUnixMs)
    {
        long dayStart = DayStartUnixMs(nowUnixMs);
        _ = _entries.RemoveAll(entry => entry.EndedUnixMs < dayStart);
        bool met = false;
        int firstScored = 0;
        int secondScored = 0;
        foreach (GuildWarDayEntry entry in _entries)
        {
            met |= ((entry.FirstGuildId == first && entry.SecondGuildId == second) || (entry.FirstGuildId == second && entry.SecondGuildId == first)) &&
                (entry.FirstRenown > 0 || entry.SecondRenown > 0);
            firstScored += Earned(entry, first) ? 1 : 0;
            secondScored += Earned(entry, second) ? 1 : 0;
        }

        return new GuildWarDayTally(firstScored, secondScored, met);
    }

    private static bool Earned(in GuildWarDayEntry entry, Guid guild) =>
        (entry.FirstGuildId == guild && entry.FirstRenown > 0) || (entry.SecondGuildId == guild && entry.SecondRenown > 0);
}
