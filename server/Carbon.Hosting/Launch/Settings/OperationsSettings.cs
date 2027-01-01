// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Microsoft.Extensions.Logging;

namespace Carbon.Hosting.Launch.Settings;

/// <summary>What the person running the server sets at the start: logging, the stop notice and backups.</summary>
public sealed record OperationsSettings
{
    /// <summary>How many backups are kept when <c>CARBON_BACKUP_KEEP</c> is not set.</summary>
    public const int DefaultBackupKeep = 14;

    /// <summary>Gets the level of the log.</summary>
    public LogLevel LogLevel { get; init; } = LogLevel.Information;

    /// <summary>Gets how long players are warned before a stop that gives notice (<c>CARBON_STOP_NOTICE_SECONDS</c>).</summary>
    public int StopNoticeSeconds { get; init; }

    /// <summary>Gets <c>CARBON_BACKUP_DIR</c>; <see langword="null"/> puts backups beside the database.</summary>
    public string? BackupDirectory { get; init; }

    /// <summary>Gets <c>CARBON_BACKUP_INTERVAL_MINUTES</c>; zero writes none by itself.</summary>
    public TimeSpan BackupInterval { get; init; }

    /// <summary>Gets <c>CARBON_BACKUP_KEEP</c>.</summary>
    public int BackupKeep { get; init; } = DefaultBackupKeep;
}
