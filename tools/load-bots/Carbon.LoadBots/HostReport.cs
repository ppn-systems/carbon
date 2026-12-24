// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.LoadBots;

/// <summary>
/// What the host process measured, written as one line of its output when it stops.
/// </summary>
/// <param name="Ticks">Tick times after warm-up.</param>
/// <param name="BytesSent">Bytes the server's connections sent over the whole run.</param>
/// <param name="BytesReceived">Bytes they received.</param>
/// <param name="ClosedSessions">Stream connections the server saw close.</param>
internal readonly record struct HostReport(TickTimes Ticks, long BytesSent, long BytesReceived, int ClosedSessions)
{
    public const string Prefix = "LOADBOTS_HOST ";

    public string Format() => Prefix + string.Create(
        CultureInfo.InvariantCulture,
        $"{this.Ticks.Count} {this.Ticks.P50:R} {this.Ticks.P99:R} {this.Ticks.Max:R} {this.Ticks.Overruns} {this.Ticks.PerSecond:R} {this.BytesSent} {this.BytesReceived} {this.ClosedSessions}");

    public static bool TryParse(string line, out HostReport report)
    {
        report = default;
        if (!line.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        string[] parts = line[Prefix.Length..].Split(' ');
        if (parts.Length != 9)
        {
            return false;
        }

        CultureInfo culture = CultureInfo.InvariantCulture;
        report = new HostReport(
            new TickTimes(
                int.Parse(parts[0], culture),
                double.Parse(parts[1], culture),
                double.Parse(parts[2], culture),
                double.Parse(parts[3], culture),
                int.Parse(parts[4], culture),
                double.Parse(parts[5], culture)),
            long.Parse(parts[6], culture),
            long.Parse(parts[7], culture),
            int.Parse(parts[8], culture));
        return true;
    }
}
