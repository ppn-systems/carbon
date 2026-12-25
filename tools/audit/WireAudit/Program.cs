// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;

namespace WireAudit;

/// <summary>Reads the arguments of <see cref="AuditRun"/>.</summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args is ["--self-test"])
        {
            return SelfTest.Run();
        }

        bool reverse = args.Contains("--reverse", StringComparer.Ordinal);
        string? path = args.FirstOrDefault(static a => a != "--reverse");
        string root = path is null ? SourceTree.FindRepoRoot() : Path.GetFullPath(path);
        Console.Out.Write(AuditRun.Render(root, SourceTree.Read(root, reverse)));
        return 0;
    }
}
