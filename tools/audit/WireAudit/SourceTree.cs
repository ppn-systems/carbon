// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WireAudit;

/// <summary>The production source files of a repository, as repository-relative path and text.</summary>
internal static class SourceTree
{
    private static readonly string[] s_sourceRoots = ["contracts", "engine", "graphics", "server", "app", "desktop", "wasm"];

    public static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(Environment.CurrentDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "contracts")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("repository root (contracts/) not found");
    }

    /// <param name="root">Repository to read.</param>
    /// <param name="reverse">Reads the source roots and their files backwards: the report must come out the same.</param>
    public static IEnumerable<(string Path, string Source)> Read(string root, bool reverse)
    {
        IEnumerable<string> dirs = reverse ? s_sourceRoots.Reverse() : s_sourceRoots;
        foreach (string dir in dirs)
        {
            string full = Path.Combine(root, dir);
            if (!Directory.Exists(full))
            {
                continue;
            }

            List<string> files = [.. Directory.EnumerateFiles(full, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];
            if (reverse)
            {
                files.Reverse();
            }

            foreach (string file in files)
            {
                string rel = Path.GetRelativePath(root, file).Replace('\\', '/');
                if (rel.Contains("/obj/", StringComparison.Ordinal) || rel.Contains("/bin/", StringComparison.Ordinal))
                {
                    continue;
                }

                yield return (rel, File.ReadAllText(file));
            }
        }
    }
}
