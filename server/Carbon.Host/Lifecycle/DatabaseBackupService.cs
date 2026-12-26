// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Host.Configuration;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle;

/// <summary>
/// Writes one database backup at a time, on demand (<c>/backup</c>) and on a schedule, off the tick. One that has begun
/// runs to its end: the stop waits for it (<see cref="FinishAsync"/>) and none begins once it has (ADR-175 D4).
/// </summary>
internal sealed class DatabaseBackupService : IServerBackupPort
{
    private readonly Func<CancellationToken, Task<string>>? _write;
    private readonly Func<CancellationToken, Task> _save;
    private readonly ServerTexts _texts;
    private readonly ILogger _logger;
    private readonly TimeSpan _interval;
    private readonly TimeProvider _time;
    private readonly CancellationToken _stopping;
    private readonly Lock _gate = new();
    private Task<(bool Ok, string Message)> _running = Task.FromResult((false, string.Empty));
    private long _lastScheduled;

    /// <summary>Initializes a new instance of the <see cref="DatabaseBackupService"/> class.</summary>
    /// <param name="write">
    /// Writes a backup and returns its path; <see langword="null"/> when this database is backed up by its own tools.
    /// </param>
    /// <param name="save">Saves everything held in memory, so the backup is as new as the world.</param>
    /// <param name="texts">The answers.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="interval">How often <see cref="Step"/> writes one; zero never.</param>
    /// <param name="time">Clock.</param>
    /// <param name="stopping">Cancelled once the server stops.</param>
    public DatabaseBackupService(
        Func<CancellationToken, Task<string>>? write,
        Func<CancellationToken, Task> save,
        ServerTexts texts,
        ILogger logger,
        TimeSpan interval,
        TimeProvider time,
        CancellationToken stopping = default)
    {
        _stopping = stopping;
        _write = write;
        _save = save ?? throw new ArgumentNullException(nameof(save));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _interval = interval;
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _lastScheduled = time.GetTimestamp();
    }

    /// <summary>Completes when the last backup that has begun, scheduled or asked for, has ended.</summary>
    public Task Running
    {
        get
        {
            lock (_gate)
            {
                return _running;
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>The token is not taken: a backup that has begun is not cancelled.</remarks>
    public Task<(bool Ok, string Message)> BackupAsync(CancellationToken ct = default)
    {
        if (_write is null)
        {
            return Task.FromResult((false, _texts.Reply("server.backup_pg_dump")));
        }

        lock (_gate)
        {
            if (_stopping.IsCancellationRequested)
            {
                _logger.LogInformation("No database backup begins while the server stops.");
                return Task.FromResult((false, _texts.Reply("server.backup_failed")));
            }

            if (!_running.IsCompleted)
            {
                return Task.FromResult((false, _texts.Reply("server.backup_busy")));
            }

            // SQLite works on the caller's thread, which may be a network thread.
            _running = Task.Run(this.WriteAsync, CancellationToken.None);
            return _running;
        }
    }

    /// <summary>Starts the scheduled backup when its time has come.</summary>
    public void Step()
    {
        if (_interval <= TimeSpan.Zero || _write is null || _time.GetElapsedTime(_lastScheduled) < _interval)
        {
            return;
        }

        _lastScheduled = _time.GetTimestamp();
        _ = this.BackupAsync(CancellationToken.None);
    }

    /// <summary>Waits for a backup that still runs, for at most its share of the stop; one that needs longer is warned of.</summary>
    public async Task FinishAsync(TimeSpan share)
    {
        try
        {
            await this.Running.WaitAsync(share, _time).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            _logger.LogWarning("The database backup was not finished within {Seconds} s; the server stops without it.", share.TotalSeconds);
        }
    }

    private async Task<(bool Ok, string Message)> WriteAsync()
    {
        try
        {
            await _save(CancellationToken.None).ConfigureAwait(false);
            string path = await _write!(CancellationToken.None).ConfigureAwait(false);
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Database backup written to {Path}.", path);
            }

            return (true, _texts.Reply("server.backup_done").Replace("{file}", Path.GetFileName(path), StringComparison.Ordinal));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Database backup failed.");
            return (false, _texts.Reply("server.backup_failed"));
        }
    }
}
