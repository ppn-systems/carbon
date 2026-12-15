// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Carbon.BalanceSim;

/// <summary>
/// Command line: <c>dotnet run --project tools/balance-sim/Carbon.BalanceSim -c Release -- [--profile standard|fast]
/// [--config DIR] [--out DIR] [--key N] [--title TEXT]</c>. Writes the report and exits 1 when a critical violation outside <see cref="BalanceAnalysis.PendingOwnerDecision"/> remains.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        BalanceProfile profile = BalanceProfile.Standard;
        string? config = null;
        string? output = null;
        string title = "Progression & balance simulation";
        for (int i = 0; i + 1 < args.Length; i += 2)
        {
            string value = args[i + 1];
            switch (args[i])
            {
                case "--profile":
                    profile = string.Equals(value, "fast", StringComparison.Ordinal) ? BalanceProfile.Fast : BalanceProfile.Standard;
                    break;
                case "--config":
                    config = value;
                    break;
                case "--out":
                    output = value;
                    break;
                case "--key":
                    profile = profile with { RunKey = ulong.Parse(value, CultureInfo.InvariantCulture) };
                    break;
                case "--title":
                    title = value;
                    break;
                default:
                    Console.Error.WriteLine(string.Create(CultureInfo.InvariantCulture, $"unknown option {args[i]}"));
                    return 2;
            }
        }

        config ??= BalanceContent.FindConfigDirectory(Directory.GetCurrentDirectory());
        output ??= Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(config))!, "docs", "balance");
        BalanceReportData data = BalanceAnalysis.Analyze(BalanceContent.LoadFromDirectory(config), profile);
        BalanceReportWriter.Write(data, output, title);
        Console.Out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{data.Run.TotalHours:0} h to stage {profile.TargetLevel} ({data.Run.FinalPower:N0} SM, realm {data.Run.FinalRealmTier} {data.Run.FinalRealmCode}); {data.Critical.Count()} critical ({data.Unresolved.Count()} not covered by a pending owner decision), {data.Violations.Count} total violations; report in {output}"));
        foreach (Violation v in data.Unresolved)
        {
            Console.Out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  CRITICAL {v.Kind} {v.Subject}: {v.Detail}"));
        }

        return data.Unresolved.Any() ? 1 : 0;
    }
}
