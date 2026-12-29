// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace DeadCode;

/// <summary>Loads and compiles every product and test project of a repository with MSBuild.</summary>
internal static class SolutionLoader
{
    public static async Task<IReadOnlyList<AuditProject>> LoadAsync(string root)
    {
        Stopwatch clock = Stopwatch.StartNew();
        using MSBuildWorkspace workspace = MSBuildWorkspace.Create(new Dictionary<string, string> { ["Configuration"] = "Release" });
        _ = workspace.RegisterWorkspaceFailedHandler(e =>
        {
            if (e.Diagnostic.Kind == WorkspaceDiagnosticKind.Failure)
            {
                Console.Error.WriteLine($"workspace: {e.Diagnostic.Message}");
            }
        });

        string[] files =
        [
            .. Directory.GetFiles(root, "*.csproj", SearchOption.AllDirectories)
                .Where(static p =>
                {
                    string normalized = p.Replace('\\', '/');
                    return !normalized.Contains("/artifacts/", StringComparison.Ordinal)
                        && !normalized.Contains("/tools/audit/", StringComparison.Ordinal)
                        && !normalized.Contains("/bin/", StringComparison.Ordinal)
                        && !normalized.Contains("/obj/", StringComparison.Ordinal);
                })
                .OrderBy(static p => p, StringComparer.Ordinal),
        ];
        foreach (string file in files)
        {
            if (workspace.CurrentSolution.Projects.Any(p => string.Equals(p.FilePath, file, StringComparison.Ordinal)))
            {
                continue;
            }

            _ = await workspace.OpenProjectAsync(file).ConfigureAwait(false);
        }

        Solution solution = workspace.CurrentSolution;
        Console.Error.WriteLine($"loaded {solution.Projects.Count()} projects in {clock.Elapsed.TotalSeconds:0}s");

        SourcePaths paths = new(root);
        List<AuditProject> projects = [];
        foreach (Project project in solution.Projects)
        {
            Compilation? compilation = await project.GetCompilationAsync().ConfigureAwait(false);
            if (compilation is null)
            {
                continue;
            }

            foreach (Diagnostic error in compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Take(3))
            {
                Console.Error.WriteLine($"{project.Name}: {error}");
            }

            projects.Add(new AuditProject(compilation, paths.Relative(project.FilePath ?? string.Empty), project.Name));
        }

        return projects;
    }
}
