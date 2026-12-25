// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Build.Locator;

namespace DeadCode;

/// <summary>
/// Dead-code finder (docs/archive/2026-11-audits.md).
/// <code>dotnet run --project tools/audit/DeadCode -c Release -- &lt;repo-root&gt; &lt;out.tsv&gt;</code>
/// </summary>
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args is ["--self-test"])
        {
            return SelfTest.Run();
        }

        if (args.Length < 2)
        {
            Console.Error.WriteLine("usage: DeadCode <repo-root> <out.tsv> | --self-test");
            return 2;
        }

        Stopwatch clock = Stopwatch.StartNew();
        string root = Path.GetFullPath(args[0]);
        _ = MSBuildLocator.RegisterDefaults();
        IReadOnlyList<AuditProject> projects = await SolutionLoader.LoadAsync(root).ConfigureAwait(false);
        DeadCodeReport report = DeadCodeAudit.Run(new SourcePaths(root), projects);
        await File.WriteAllTextAsync(args[1], report.Tsv).ConfigureAwait(false);
        Console.Error.WriteLine($"{report.Counts}; {clock.Elapsed.TotalSeconds:0}s");
        return 0;
    }
}
