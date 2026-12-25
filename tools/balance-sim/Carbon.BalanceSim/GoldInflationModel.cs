// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Economy.Config;
using Carbon.Economy.Config.Modeling;

namespace Carbon.BalanceSim;

/// <summary>Gold sinks per stage band against the design share, and a wallet that only grows.</summary>
internal static class GoldInflationModel
{
    /// <summary>Flags weak sinks and endgame inflation.</summary>
    public static void Check(EconomyConfig economy, SimulationResult run, List<Violation> violations)
    {
        IReadOnlyList<GoldBandRow> bands = run.GoldBands;
        foreach (GoldBandRow band in bands)
        {
            int lookupLevel = Math.Min(band.MaxLevel, economy.MaxLevel);
            LevelRange? target = economy.DesignTargets.SinkShare.FirstOrDefault(r => r.MinLevel <= lookupLevel && lookupLevel <= r.MaxLevel);
            if (target is not null && band.SinkShare < target.Min)
            {
                violations.Add(new Violation(Severity.Warning, "gold-sinks", Invariant($"stages {band.MinLevel}–{band.MaxLevel}"), Invariant($"sinks remove {band.SinkShare:P0} of income (design minimum {target.Min:P0})")));
            }
        }

        // Unbounded: the wallet keeps growing band after band while the last band's sinks fall below the design share.
        if (bands.Count >= 3)
        {
            GoldBandRow last = bands[^1];
            bool rising = bands[^1].GoldAtEnd > bands[^2].GoldAtEnd && bands[^2].GoldAtEnd > bands[^3].GoldAtEnd;
            int lookupLevel = Math.Min(last.MaxLevel, economy.MaxLevel);
            LevelRange? target = economy.DesignTargets.SinkShare.FirstOrDefault(r => r.MinLevel <= lookupLevel && lookupLevel <= r.MaxLevel);
            if (rising && target is not null && last.SinkShare < target.Min)
            {
                violations.Add(new Violation(Severity.Critical, "gold-inflation", "endgame", Invariant($"wallet {bands[^3].GoldAtEnd:N0} → {bands[^2].GoldAtEnd:N0} → {last.GoldAtEnd:N0} with only {last.SinkShare:P0} of income sunk at stages {last.MinLevel}–{last.MaxLevel}")));
            }
        }
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
