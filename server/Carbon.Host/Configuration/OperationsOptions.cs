// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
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
        ArgumentNullException.ThrowIfNull(readEnv);
        LogLevel level = LogLevel.Information;
        if (readEnv("CARBON_LOG_LEVEL") is { Length: > 0 } rawLevel)
        {
            if (!Enum.TryParse(rawLevel.Trim(), ignoreCase: true, out level) || !Enum.IsDefined(level))
            {
                throw new InvalidOperationException("CARBON_LOG_LEVEL must be Trace, Debug, Information, Warning, Error, Critical or None.");
            }
        }

        string? directory = readEnv("CARBON_BACKUP_DIR")?.Trim();
        return new OperationsOptions
        {
            LogLevel = level,
            StopNoticeSeconds = ReadInt(readEnv, "CARBON_STOP_NOTICE_SECONDS", 0, 0, MaxStopNoticeSeconds),
            BackupDirectory = string.IsNullOrEmpty(directory) ? null : directory,
            BackupInterval = TimeSpan.FromMinutes(ReadInt(readEnv, "CARBON_BACKUP_INTERVAL_MINUTES", 0, 0, 525_600)),
            BackupKeep = ReadInt(readEnv, "CARBON_BACKUP_KEEP", DefaultBackupKeep, 1, 100_000),
        };
    }

    private static int ReadInt(Func<string, string?> readEnv, string name, int fallback, int min, int max)
    {
        if (readEnv(name) is not { Length: > 0 } raw)
        {
            return fallback;
        }

        return int.TryParse(raw.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value >= min && value <= max
            ? value
            : throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"{name} must be a whole number from {min} to {max}."));
    }
}
