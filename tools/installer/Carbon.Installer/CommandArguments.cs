// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Carbon.Installer.Localization;

namespace Carbon.Installer;

/// <summary>Parsed command-line arguments for the Carbon installer, updater, and uninstaller.</summary>
public sealed record CommandArguments(
    CommandMode Mode,
    bool Silent,
    string InstallDir,
    string? StagedZipPath,
    int WaitPid,
    string? TargetVersion,
    bool LaunchAfter,
    bool Confirmed = false,
    UiLanguage? Language = null,
    bool CreateDesktopShortcut = true,
    bool CreateStartMenuShortcut = true,
    bool InstallDirExplicit = false,
    bool FromMsi = false,
    bool PurgeMods = false,
    bool PurgePlayerData = false,
    string? GitHubToken = null,
    bool FromTemp = false)
{
    /// <summary>Parses command-line arguments into <see cref="CommandArguments"/>.</summary>
    public static CommandArguments Parse(string[] args, string defaultInstallDir, string? executableName = null)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(defaultInstallDir);

        CommandMode mode = IsUninstallExecutable(executableName)
            ? CommandMode.Uninstall
            : CommandMode.Install;
        bool modeExplicit = false;
        bool silent = false;
        string installDir = defaultInstallDir;
        string? stagedZipPath = null;
        int waitPid = 0;
        string? targetVersion = null;
        bool launchAfter = mode != CommandMode.Uninstall;
        bool confirmed = false;
        UiLanguage? language = null;
        bool createDesktopShortcut = true;
        bool createStartMenuShortcut = true;
        bool installDirExplicit = false;
        bool fromMsi = false;
        bool purgeMods = false;
        bool purgePlayerData = false;
        string? gitHubToken = null;
        bool fromTemp = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (string.Equals(arg, "--install", StringComparison.OrdinalIgnoreCase))
            {
                mode = CommandMode.Install;
                modeExplicit = true;
                launchAfter = true;
            }
            else if (string.Equals(arg, "--apply-staged", StringComparison.OrdinalIgnoreCase))
            {
                mode = CommandMode.ApplyStaged;
                modeExplicit = true;
                launchAfter = true;
            }
            else if (string.Equals(arg, "--uninstall", StringComparison.OrdinalIgnoreCase))
            {
                mode = CommandMode.Uninstall;
                modeExplicit = true;
                launchAfter = false;
            }
            else if (string.Equals(arg, "--from-msi", StringComparison.OrdinalIgnoreCase))
            {
                fromMsi = true;
            }
            else if (string.Equals(arg, "--silent", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(arg, "/S", StringComparison.OrdinalIgnoreCase))
            {
                silent = true;
            }
            else if (string.Equals(arg, "--no-launch", StringComparison.OrdinalIgnoreCase))
            {
                launchAfter = false;
            }
            else if (string.Equals(arg, "--install-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                installDir = args[++i];
                installDirExplicit = true;
            }
            else if (string.Equals(arg, "--staged-zip", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                stagedZipPath = args[++i];
            }
            else if (string.Equals(arg, "--wait-pid", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                _ = int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out waitPid);
            }
            else if (string.Equals(arg, "--version", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                targetVersion = args[++i];
            }
            else if (string.Equals(arg, "--confirmed", StringComparison.OrdinalIgnoreCase))
            {
                confirmed = true;
            }
            else if (string.Equals(arg, "--lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                string langArg = args[++i];
                language = string.Equals(langArg, "en", StringComparison.OrdinalIgnoreCase)
                    ? UiLanguage.English
                    : UiLanguage.Vietnamese;
            }
            else if (string.Equals(arg, "--desktop-shortcut", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                createDesktopShortcut = ParseBoolFlag(args[++i]);
            }
            else if (string.Equals(arg, "--start-menu-shortcut", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                createStartMenuShortcut = ParseBoolFlag(args[++i]);
            }
            else if (string.Equals(arg, "--purge-mods", StringComparison.OrdinalIgnoreCase))
            {
                purgeMods = true;
                if (i + 1 < args.Length && IsBoolLiteral(args[i + 1]))
                {
                    purgeMods = ParseBoolFlag(args[++i]);
                }
            }
            else if (string.Equals(arg, "--purge-user-data", StringComparison.OrdinalIgnoreCase))
            {
                purgePlayerData = true;
                if (i + 1 < args.Length && IsBoolLiteral(args[i + 1]))
                {
                    purgePlayerData = ParseBoolFlag(args[++i]);
                }
            }
            else if (string.Equals(arg, "--github-token", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                gitHubToken = args[++i];
            }
            else if (string.Equals(arg, "--from-temp", StringComparison.OrdinalIgnoreCase))
            {
                fromTemp = true;
            }
        }

        if (!modeExplicit && IsUninstallExecutable(executableName))
        {
            mode = CommandMode.Uninstall;
            launchAfter = false;
        }

        return new CommandArguments(
            mode,
            silent,
            installDir,
            stagedZipPath,
            waitPid,
            targetVersion,
            launchAfter,
            confirmed,
            language,
            createDesktopShortcut,
            createStartMenuShortcut,
            installDirExplicit,
            fromMsi,
            purgeMods,
            purgePlayerData,
            gitHubToken,
            fromTemp);
    }

    /// <summary>Builds the command-line arguments passed when relaunching the uninstaller from <c>%TEMP%</c>.</summary>
    public string[] ToTempRelaunchArguments(int parentProcessId, string resolvedInstallDir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resolvedInstallDir);

        List<string> args =
        [
            "--uninstall",
            "--from-temp",
            "--wait-pid",
            parentProcessId.ToString(CultureInfo.InvariantCulture),
            "--install-dir",
            resolvedInstallDir,
        ];

        if (this.Silent)
        {
            args.Add("--silent");
        }

        if (this.Confirmed)
        {
            args.Add("--confirmed");
        }

        if (this.Language is UiLanguage language)
        {
            args.Add("--lang");
            args.Add(language == UiLanguage.English ? "en" : "vi");
        }

        if (this.PurgeMods)
        {
            args.Add("--purge-mods");
            args.Add("1");
        }

        if (this.PurgePlayerData)
        {
            args.Add("--purge-user-data");
            args.Add("1");
        }

        return [.. args];
    }

    private static bool IsUninstallExecutable(string? executableName)
    {
        if (string.IsNullOrWhiteSpace(executableName))
        {
            return false;
        }

        string name = Path.GetFileNameWithoutExtension(executableName.Trim());
        return string.Equals(name, "Uninstall", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "Uninstaller", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsBoolLiteral(string value) =>
        string.Equals(value, "1", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "0", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);

    private static bool ParseBoolFlag(string value) =>
        string.Equals(value, "1", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
}
