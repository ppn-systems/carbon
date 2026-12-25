// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Configuration;

/// <summary>What the person running the server sets through the environment: logging, the stop notice and backups.</summary>
internal sealed record OperationsOptions
{
    /// <summary>The most a SIGTERM may wait, so that the stop fits the compose file's <c>stop_grace_period</c>.</summary>
    public const int MaxStopNoticeSeconds = 15;

    /// <summary>How many backups are kept when <c>CARBON_BACKUP_KEEP</c> is not set.</summary>
    public const int DefaultBackupKeep = 14;

    /// <summary>Gets <c>CARBON_LOG_LEVEL</c>.</summary>
    public LogLevel LogLevel { get; init; } = LogLevel.Information;

    /// <summary>Gets <c>CARBON_STOP_NOTICE_SECONDS</c>: how long players are warned after a SIGTERM.</summary>
    public int StopNoticeSeconds { get; init; }

    /// <summary>Gets <c>CARBON_BACKUP_DIR</c>; <see langword="null"/> puts backups beside the database.</summary>
    public string? BackupDirectory { get; init; }

    /// <summary>Gets <c>CARBON_BACKUP_INTERVAL_MINUTES</c>; zero writes none by itself.</summary>
    public TimeSpan BackupInterval { get; init; }

    /// <summary>Gets <c>CARBON_BACKUP_KEEP</c>.</summary>
    public int BackupKeep { get; init; } = DefaultBackupKeep;

    /// <summary>Reads the options; a malformed value fails the start instead of being ignored.</summary>
    /// <exception cref="InvalidOperationException">A variable is set and is not a value it may have.</exception>
    public static OperationsOptions FromEnvironment(Func<string, string?> readEnv)
    {
        VariableReader variables = new(readEnv);
        (string Word, LogLevel Value)[] levels = [.. Enum.GetValues<LogLevel>().Select(static level => (level.ToString(), level))];
        return new OperationsOptions
        {
            LogLevel = variables.Word<LogLevel>("CARBON_LOG_LEVEL", levels) ?? LogLevel.Information,
            StopNoticeSeconds = (int)(variables.Number("CARBON_STOP_NOTICE_SECONDS", 0UL, MaxStopNoticeSeconds) ?? 0UL),
            BackupDirectory = variables.Text("CARBON_BACKUP_DIR"),
            BackupInterval = TimeSpan.FromMinutes(variables.Number("CARBON_BACKUP_INTERVAL_MINUTES", 0UL, 525_600UL) ?? 0UL),
            BackupKeep = (int)(variables.Number("CARBON_BACKUP_KEEP", 1UL, 100_000UL) ?? DefaultBackupKeep),
        };
    }
}
