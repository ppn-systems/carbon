// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Carbon.Testing;

/// <summary>
/// Shared repository and <c>resources/config</c> path lookup linked into every test project via
/// <c>tests/Directory.Build.props</c> (audit round 3, DUP-10).
/// </summary>
internal static class RepositoryPaths
{
    private static readonly Lazy<string> s_root = new(LocateRoot);

    /// <summary>Gets the absolute path to the repository root containing <c>Carbon.slnx</c>.</summary>
    public static string Root => s_root.Value;

    /// <summary>Gets the absolute path to <c>resources/config</c>.</summary>
    public static string ConfigDirectory => Path.Combine(Root, "resources", "config");

    /// <summary>Returns the absolute path to a file inside <c>resources/config</c>.</summary>
    public static string ConfigFile(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        return Path.Combine(ConfigDirectory, fileName);
    }

    /// <summary>
    /// The C# files of the client, <c>app/</c> and <c>desktop/</c>, without build output. A layer with none fails, so a
    /// scan cannot pass on nothing.
    /// </summary>
    public static IReadOnlyList<string> ClientFiles() => [.. FilesOf("app"), .. FilesOf("desktop")];

    private static string[] FilesOf(string layer)
    {
        string build = $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}";
        string[] files = [.. Directory.EnumerateFiles(Path.Combine(Root, layer), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains(build, StringComparison.Ordinal))];
        return files.Length > 0 ? files : throw new InvalidOperationException($"the scan found no source file under '{layer}'");
    }

    private static string LocateRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Carbon.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException(
            "Carbon.slnx not found above the test output directory: " + AppContext.BaseDirectory);
    }
}
