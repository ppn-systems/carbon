// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;

namespace Carbon.Installer.Catalog;

/// <summary>Resolves an optional GitHub token from CLI arguments, environment variables, or local GitHub CLI.</summary>
public static class GitHubTokenProbe
{
    private static readonly string[] s_environmentVariables =
    [
        "CARBON_GITHUB_TOKEN",
        "GITHUB_TOKEN",
        "GH_TOKEN",
    ];

    /// <summary>Resolves a GitHub token without throwing or logging if none is configured.</summary>
    public static string? Resolve(string? explicitToken = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitToken))
        {
            return explicitToken.Trim();
        }

        foreach (string variableName in s_environmentVariables)
        {
            string? value = Environment.GetEnvironmentVariable(variableName);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        try
        {
            using Process? gh = Process.Start(new ProcessStartInfo
            {
                FileName = "gh",
                Arguments = "auth token",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            });

            if (gh is null)
            {
                return null;
            }

            string token = gh.StandardOutput.ReadToEnd().Trim();
            if (!gh.WaitForExit(1500) || gh.ExitCode != 0 || string.IsNullOrWhiteSpace(token))
            {
                return null;
            }

            return token;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}
