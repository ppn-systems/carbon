// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Carbon.BalanceSim;

/// <summary>
/// An income source other than hunting at the stage of one gold band. A repeatable source may not bring more than
/// <see cref="Limit"/> times what hunting brings there.
/// </summary>
/// <param name="Source">Source code.</param>
/// <param name="MinLevel">First stage of the band.</param>
/// <param name="MaxLevel">Last stage of the band.</param>
/// <param name="GoldPerHour">Gold per hour of the source, items at the best price a trader pays.</param>
/// <param name="Hunting">Gold looted and sales per hour of the run in the band.</param>
/// <param name="Repeatable">Whether a character can earn it again and again.</param>
/// <param name="Basis">What the rate assumes.</param>
internal sealed record IncomeSourceRow(string Source, int MinLevel, int MaxLevel, double GoldPerHour, double Hunting, bool Repeatable, string Basis)
{
    /// <summary>A repeatable source above this multiple of hunting is a violation.</summary>
    public const double Limit = 1.5d;

    /// <summary>Gets the stage the band is measured at.</summary>
    public int Level => (this.MinLevel + this.MaxLevel) / 2;

    /// <summary>Gets the rate as a share of the hunting income.</summary>
    public double Share => this.Hunting <= 0d ? 0d : this.GoldPerHour / this.Hunting;

    /// <summary>The bands of the run that hold play time, with their hunting income per hour.</summary>
    public static IEnumerable<(int MinLevel, int MaxLevel, int Level, double Hunting)> Bands(SimulationResult run) =>
        run.GoldBands.Where(b => b.HuntingPlayHours > 0d).Select(b => (b.MinLevel, b.MaxLevel, (b.MinLevel + b.MaxLevel) / 2, b.Faucets / b.HuntingPlayHours));

    /// <summary>Flags every repeatable source above <see cref="Limit"/> times hunting.</summary>
    public static void Check(IReadOnlyList<IncomeSourceRow> rows, List<Violation> violations)
    {
        ArgumentNullException.ThrowIfNull(rows);
        foreach (IncomeSourceRow row in rows)
        {
            if (row.Repeatable && row.Share > Limit)
            {
                violations.Add(new Violation(
                    Severity.Critical,
                    "income-source",
                    string.Create(CultureInfo.InvariantCulture, $"{row.Source} {row.MinLevel}-{row.MaxLevel}"),
                    string.Create(CultureInfo.InvariantCulture, $"{row.GoldPerHour:N0} gold/h is {row.Share:0.00} x hunting ({row.Hunting:N0}), limit {Limit:0.0} x")));
            }
        }
    }
}
