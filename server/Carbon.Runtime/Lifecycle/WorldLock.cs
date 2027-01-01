// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Carbon.Runtime.Lifecycle;

/// <summary>
/// Keeps a local world open in one host at a time: an exclusive handle on <c>world.lock</c> beside the database
/// directory. The handle is the lock, not the file, so the system frees it when the process ends, however it ends.
/// </summary>
internal static class WorldLock
{
    /// <summary>Lock file name placed in the parent folder of the local world's database directory.</summary>
    public const string FileName = "world.lock";

    /// <summary>How long a new host waits for the previous one to finish saving.</summary>
    public static readonly TimeSpan OldServerWait = TimeSpan.FromSeconds(8);

    private static readonly TimeSpan s_retryDelay = TimeSpan.FromMilliseconds(100);

    /// <summary>Takes the lock of the world whose database directory is <paramref name="databaseDirectory"/>.</summary>
    /// <param name="databaseDirectory">Database directory of the local world.</param>
    /// <param name="wait">How long to wait for another host to let go.</param>
    /// <returns>The held lock, to be disposed after the database; <see langword="null"/> when another host kept it.</returns>
    public static async Task<FileStream?> TryAcquireAsync(string databaseDirectory, TimeSpan wait)
    {
        string trimmed = Path.TrimEndingDirectorySeparator(Path.GetFullPath(databaseDirectory));
        string worldDir = Path.GetDirectoryName(trimmed) ?? trimmed;
        string path = Path.Combine(worldDir, FileName);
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
