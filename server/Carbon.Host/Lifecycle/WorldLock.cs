// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace Carbon.Host.Lifecycle;

/// <summary>
/// Keeps a local world open in one host at a time: an exclusive handle on a file beside the database. The handle is the
/// lock, not the file, so the system frees it when the process ends, however it ends.
/// </summary>
internal static class WorldLock
{
    /// <summary>The process exit code of a host that found its world open in another host.</summary>
    public const int AlreadyOpenExitCode = 3;

    /// <summary>Appended to the database path; the client looks for the same name before it deletes a world.</summary>
    public const string FileSuffix = ".lock";

    /// <summary>How long a new host waits for the previous one to finish saving.</summary>
    public static readonly TimeSpan OldHostWait = TimeSpan.FromSeconds(8);

    private static readonly TimeSpan s_retryDelay = TimeSpan.FromMilliseconds(100);

    /// <summary>Takes the lock of the database file that <paramref name="connectionString"/> names.</summary>
    /// <param name="connectionString">SQLite connection string of the world.</param>
    /// <param name="wait">How long to wait for another host to let go.</param>
    /// <returns>The held lock, to be disposed after the stores; <see langword="null"/> when another host kept it.</returns>
    public static async Task<FileStream?> TryAcquireAsync(string connectionString, TimeSpan wait)
    {
        string path = Path.GetFullPath(new SqliteConnectionStringBuilder(connectionString).DataSource) + FileSuffix;
        long deadline = Environment.TickCount64 + (long)wait.TotalMilliseconds;
        while (true)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (File.Exists(path))
            {
                if (Environment.TickCount64 >= deadline)
                {
                    return null;
                }
            }

            await Task.Delay(s_retryDelay, CancellationToken.None).ConfigureAwait(false);
        }
    }
}
