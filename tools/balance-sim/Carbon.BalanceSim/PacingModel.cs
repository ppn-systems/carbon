// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Carbon.BalanceSim;

/// <summary>No stage takes far longer or shorter than the one before it.</summary>
internal static class PacingModel
{
    /// <summary>Flags jumps in the hours a stage takes.</summary>
    public static void Check(SimulationResult run, List<Violation> violations)
    {
        for (int i = 2; i < run.Levels.Count - 1; i++)
        {
            LevelRow previous = run.Levels[i - 1];
            LevelRow current = run.Levels[i];
            if (previous.HoursInLevel > 0.10d && (current.HoursInLevel > 3d * previous.HoursInLevel || current.HoursInLevel < previous.HoursInLevel / 3d))
            {
                violations.Add(new Violation(Severity.Warning, "pacing", Invariant($"stage {current.Level}"), Invariant($"{current.HoursInLevel:0.00} h after {previous.HoursInLevel:0.00} h at stage {previous.Level}")));
            }
        }
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
