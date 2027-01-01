// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Host.Launch.Parsing;
using Carbon.Hosting.Launch;
using Carbon.Hosting.Launch.Settings;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Launch;

/// <summary>What the person running the server sets through the environment: logging, the stop notice and backups.</summary>
internal static class OperationsVariables
{
    /// <summary>Reads the options; a malformed value fails the start instead of being ignored.</summary>
    /// <exception cref="RefusedSettingException">A variable is set and is not a value it may have.</exception>
    public static OperationsSettings Read(Func<string, string?> readEnv)
    {
        VariableReader variables = new(readEnv);
        (string Word, LogLevel Value)[] levels = [.. Enum.GetValues<LogLevel>().Select(static level => (level.ToString(), level))];
        return new OperationsSettings
        {
            LogLevel = variables.Word<LogLevel>("CARBON_LOG_LEVEL", levels) ?? LogLevel.Information,
            StopNoticeSeconds = (int)(variables.Number("CARBON_STOP_NOTICE_SECONDS", 0UL, ShutdownTimeouts.LongestNoticeSeconds) ?? 0UL),
            BackupDirectory = variables.Text("CARBON_BACKUP_DIR"),
            BackupInterval = TimeSpan.FromMinutes(variables.Number("CARBON_BACKUP_INTERVAL_MINUTES", 0UL, 525_600UL) ?? 0UL),
            BackupKeep = (int)(variables.Number("CARBON_BACKUP_KEEP", 1UL, 100_000UL) ?? OperationsSettings.DefaultBackupKeep),
        };
    }
}
