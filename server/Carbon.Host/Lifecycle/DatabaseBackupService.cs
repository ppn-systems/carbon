// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Host.Configuration;
using Microsoft.Extensions.Logging;

namespace Carbon.Host.Lifecycle;

/// <summary>Writes one database backup at a time, on demand (<c>/backup</c>) and on a schedule, off the tick.</summary>
internal sealed class DatabaseBackupService : IServerBackupPort
{
    private readonly Func<CancellationToken, Task<string>>? _write;
    private readonly Func<CancellationToken, Task> _save;
    private readonly ServerTexts _texts;
    private readonly ILogger _logger;
    private readonly TimeSpan _interval;
    private readonly TimeProvider _time;
    private Task _scheduled = Task.CompletedTask;
    private long _lastScheduled;
    private int _isRunning;

    /// <summary>Initializes a new instance of the <see cref="DatabaseBackupService"/> class.</summary>
    /// <param name="write">
    /// Writes a backup and returns its path; <see langword="null"/> when this database is backed up by its own tools.
    /// </param>
    /// <param name="save">Saves everything held in memory, so the backup is as new as the world.</param>
    /// <param name="texts">The answers.</param>
    /// <param name="logger">Logger.</param>
    /// <param name="interval">How often <see cref="Step"/> writes one; zero never.</param>
    /// <param name="time">Clock.</param>
    public DatabaseBackupService(
        Func<CancellationToken, Task<string>>? write,
        Func<CancellationToken, Task> save,
        ServerTexts texts,
        ILogger logger,
        TimeSpan interval,
        TimeProvider time)
    {
        _write = write;
        _save = save ?? throw new ArgumentNullException(nameof(save));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _interval = interval;
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _lastScheduled = time.GetTimestamp();
    }

    /// <summary>Completes when the last scheduled backup has ended.</summary>
    public Task Scheduled => _scheduled;

    /// <inheritdoc/>
    public async Task<(bool Ok, string Message)> BackupAsync(CancellationToken ct = default)
    {
        if (_write is null)
        {
            return (false, _texts.Reply("server.backup_pg_dump"));
        }

        if (Interlocked.Exchange(ref _isRunning, 1) != 0)
        {
            return (false, _texts.Reply("server.backup_busy"));
        }

        try
        {
            // SQLite works on the caller's thread, which may be a network thread.
            string path = await Task.Run(
                async () =>
                {
                    await _save(ct).ConfigureAwait(false);
                    return await _write(ct).ConfigureAwait(false);
                },
                ct).ConfigureAwait(false);
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Database backup written to {Path}.", path);
            }

            return (true, _texts.Reply("server.backup_done").Replace("{file}", Path.GetFileName(path), StringComparison.Ordinal));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            _logger.LogError(ex, "Database backup failed.");
            return (false, _texts.Reply("server.backup_failed"));
        }
        finally
        {
            Volatile.Write(ref _isRunning, 0);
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
        _scheduled = this.BackupAsync(CancellationToken.None);
    }
}
