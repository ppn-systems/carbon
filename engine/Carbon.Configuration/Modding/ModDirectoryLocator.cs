// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;

namespace Carbon.Configuration.Modding;

/// <summary>
/// Resolves the active community <c>mods/</c> directory consistently across desktop client and dedicated host
/// (ADR-069).
/// </summary>
public static class ModDirectoryLocator
{
    /// <summary>Directory name expected when auto-probing beside binaries, working directory, or repository root.</summary>
    public const string DefaultFolderName = "mods";

    /// <summary>
    /// Resolves an explicit <paramref name="configuredDirectory"/> when non-empty; otherwise probes an existing
    /// <c>mods</c> folder in <see cref="AppContext.BaseDirectory"/>, <see cref="Environment.CurrentDirectory"/>, or
    /// the parent repository directory above <paramref name="configDirectory"/>.
    /// </summary>
    public static string? Resolve(string? configuredDirectory, string? configDirectory = null)
    {
        if (!string.IsNullOrWhiteSpace(configuredDirectory))
        {
            return Path.GetFullPath(configuredDirectory.Trim());
        }

        string baseMods = Path.Combine(AppContext.BaseDirectory, DefaultFolderName);
        if (Directory.Exists(baseMods))
        {
            return baseMods;
        }

        string cwdMods = Path.Combine(Environment.CurrentDirectory, DefaultFolderName);
        if (Directory.Exists(cwdMods))
        {
            return cwdMods;
        }

        if (!string.IsNullOrWhiteSpace(configDirectory))
        {
            string? resourcesParent = Directory.GetParent(configDirectory)?.Parent?.FullName;
            if (!string.IsNullOrWhiteSpace(resourcesParent))
            {
                string repoMods = Path.Combine(resourcesParent, DefaultFolderName);
                if (Directory.Exists(repoMods))
                {
                    return repoMods;
                }
            }
        }

        return null;
    }
}
