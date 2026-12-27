// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Seasons;
using Carbon.Economy.Seasons;

namespace Carbon.Application.World.Seasons;

/// <summary>Which event runs: by the administrator's switch and then the calendar, where the world has both (ADR-109).</summary>
internal sealed class SeasonNow(WorldTables tables, SeasonSwitch seasonSwitch, TimeProvider time)
{
    /// <summary>The switch value that hands the season back to the calendar.</summary>
    public const byte FollowsCalendar = byte.MaxValue;

    /// <summary>Gets the event running now.</summary>
    public SeasonKind Current() => this.Current(out _);

    /// <summary>Gets the event running now and when it ends, 0 for one without an end.</summary>
    public SeasonKind Current(out long endsAtUnixSeconds)
    {
        endsAtUnixSeconds = 0L;
        if (tables is not { Seasons: { } calendar, Festivals: not null })
        {
            return SeasonKind.None;
        }

        if (seasonSwitch.Forced is { } forced)
        {
            return forced;
        }

        if (!calendar.TryGetActive(time.GetUtcNow().ToUnixTimeSeconds(), out SeasonWindow window))
        {
            return SeasonKind.None;
        }

        endsAtUnixSeconds = window.EndUnix;
        return window.Season;
    }

    /// <summary>Runs on the tick. A forced season applies to every world at its next second.</summary>
    public OpStatus TrySwitch(ushort season)
    {
        if (season != FollowsCalendar && season > (ushort)SeasonKind.Christmas)
        {
            return OpStatus.Invalid;
        }

        seasonSwitch.Force(season == FollowsCalendar ? null : (SeasonKind)season);
        return OpStatus.Ok;
    }
}
