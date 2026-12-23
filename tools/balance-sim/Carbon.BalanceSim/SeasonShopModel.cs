// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Common;
using Carbon.Economy;
using Carbon.Economy.Seasons;

namespace Carbon.BalanceSim;

/// <summary>Hours of hunting one event's whole shop takes (ADR-109 D3: about ten), at the run's own kill rate.</summary>
internal static class SeasonShopModel
{
    private const double MinHours = 7d;
    private const double MaxHours = 13d;

    public static IReadOnlyList<SeasonShopRow> Measure(GameEconomy economy, SimulationResult run)
    {
        List<SeasonShopRow> rows = [];
        if (economy is not { Seasons: { } calendar, Festivals: { } festivals })
        {
            return rows;
        }

        double killsPerHour = run.Levels.Sum(l => (double)l.Kills) / run.TotalHours;
        foreach (SeasonKind season in Enum.GetValues<SeasonKind>())
        {
            if (festivals.Get(season) is { } festival)
            {
                int tokens = festival.Offers.Sum(o => o.Tokens);
                rows.Add(new SeasonShopRow(season, tokens, killsPerHour, tokens / (killsPerHour * calendar.TokenDropChance)));
            }
        }

        return rows;
    }

    public static void Check(IReadOnlyList<SeasonShopRow> rows, List<Violation> violations)
    {
        foreach (SeasonShopRow row in rows)
        {
            if (row.Hours is < MinHours or > MaxHours)
            {
                violations.Add(new Violation(Severity.Critical, "season-shop", SeasonCodes.Of(row.Season), FormattableString.Invariant($"the whole shop takes {row.Hours:0.0} h of hunting, target {MinHours:0}–{MaxHours:0} h")));
            }
        }
    }
}

/// <summary>One event's shop.</summary>
/// <param name="Season">Event.</param>
/// <param name="Tokens">Price of one of each offer.</param>
/// <param name="KillsPerHour">The run's average kill rate.</param>
/// <param name="Hours">Hours of kills that drop the price.</param>
internal sealed record SeasonShopRow(SeasonKind Season, int Tokens, double KillsPerHour, double Hours);
