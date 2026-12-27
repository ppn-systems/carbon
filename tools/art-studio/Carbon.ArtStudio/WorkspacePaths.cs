// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.ArtStudio;

/// <summary>Resolves the Carbon repository root and <c>resources/art</c> directory.</summary>
internal sealed class WorkspacePaths
{
    private WorkspacePaths(string repoRoot, string artRoot)
    {
        this.RepoRoot = repoRoot;
        this.ArtRoot = artRoot;
    }

    public string RepoRoot { get; }

    public string ArtRoot { get; }

    public static WorkspacePaths Discover()
    {
        string[] starts = [Environment.CurrentDirectory, AppContext.BaseDirectory];
        foreach (string start in starts)
        {
            DirectoryInfo? cursor = new(start);
            while (cursor is not null)
            {
                string agents = Path.Combine(cursor.FullName, "AGENTS.md");
                string slnx = Path.Combine(cursor.FullName, "Carbon.slnx");
                string art = Path.Combine(cursor.FullName, "resources", "art");
                if (File.Exists(agents) && File.Exists(slnx) && Directory.Exists(art))
                {
                    return new WorkspacePaths(cursor.FullName, art);
                }

                cursor = cursor.Parent;
            }
        }

        throw new DirectoryNotFoundException("Could not locate Carbon repository root (AGENTS.md + Carbon.slnx + resources/art).");
    }

    public string ResolveAssetInput(string input)
    {
        if (File.Exists(input) || Directory.Exists(input))
        {
            return Path.GetFullPath(input);
        }

        string candidate = input.EndsWith(".cvg.json", StringComparison.OrdinalIgnoreCase) ? input : input + ".cvg.json";
        string underArt = Path.Combine(this.ArtRoot, candidate);
        if (File.Exists(underArt))
        {
            return underArt;
        }

        string underRepo = Path.GetFullPath(Path.Combine(this.RepoRoot, input));
        if (File.Exists(underRepo) || Directory.Exists(underRepo))
        {
            return underRepo;
        }

        return Path.GetFullPath(input);
    }
}
