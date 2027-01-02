// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data.Tables.Core;
using Carbon.Application.Data.Tables.Identity;
using Carbon.Application.Data.Tables.World;
using Nalix.Database;
using Nalix.Database.Abstractions.Exceptions;

namespace Carbon.Application.Data;

/// <summary>
/// Checks that a directory holds a <c>Nalix.Database</c> of <see cref="Version"/> (ADR-119, ADR-218).
/// Foreign directories and mismatched versions are refused with <see cref="SchemaVersionException"/> without modifying any file.
/// </summary>
public static class DatabaseGuard
{
    /// <summary>The database schema version of this build.</summary>
    public const int Version = 16;

    private const string Remedy = "name an empty database directory";

    // The data source creates it when it opens a directory and leaves it there.
    private const string LockFileName = "db.lock";

    /// <summary>
    /// Refuses a non-empty directory that contains no <c>Nalix.Database</c> snapshot or WAL files before opening it. The
    /// lock file alone does not count: a start that ended before its first commit leaves only that.
    /// </summary>
    internal static void CheckDirectoryBeforeOpen(string directoryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        string fullPath = Path.GetFullPath(directoryPath);
        if (!Directory.Exists(fullPath))
        {
            return;
        }

        string[] files = Directory.GetFiles(fullPath, "*", SearchOption.TopDirectoryOnly);
        if (files.Length == 0 || (files.Length == 1 && Path.GetFileName(files[0]) == LockFileName))
        {
            return;
        }

        for (int i = 0; i < files.Length; i++)
        {
            string name = Path.GetFileName(files[i]);
            if ((name.StartsWith("snap_", StringComparison.Ordinal) && name.EndsWith(".dat", StringComparison.Ordinal)) ||
                (name.StartsWith("wal_", StringComparison.Ordinal) && name.EndsWith(".seg", StringComparison.Ordinal)))
            {
                return;
            }
        }

        throw new SchemaVersionException(fullPath, found: null, Version, Remedy);
    }

    /// <summary>Gets whether <paramref name="directoryPath"/> holds the data source's lock file.</summary>
    internal static bool HasLockFile(string directoryPath) => File.Exists(Path.Combine(directoryPath, LockFileName));

    /// <summary>
    /// Takes away the lock file that a refused open created, so the directory is left as it was. Call it after the data
    /// source is closed.
    /// </summary>
    internal static void RemoveLockFile(string directoryPath)
    {
        try
        {
            File.Delete(Path.Combine(directoryPath, LockFileName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // An empty file stays behind; the refusal on its way out says more than this would.
        }
    }

    /// <summary>
    /// Verifies that an opened <see cref="DatabaseDataSource"/> matches <see cref="Version"/>, or marks an empty database.
    /// </summary>
    internal static void EnsureVersion(DatabaseDataSource dataSource, string databaseLabel)
    {
        ArgumentNullException.ThrowIfNull(dataSource);

        long? found = dataSource.Read(static snap =>
        {
            if (snap.TryFindByKey<int, SchemaVersion>(1, out SchemaVersion row))
            {
                return (long?)row.Version;
            }

            if (snap.Count<Guid, Account>() > 0 ||
                snap.Count<Guid, Character>() > 0 ||
                snap.Count<string, WorldSettings>() > 0 ||
                snap.Count<int, GameplaySecret>() > 0)
            {
                return -1L;
            }

            return null;
        });

        if (found is null)
        {
            _ = dataSource.ExecuteTransaction(static tx =>
            {
                _ = tx.Table<int, SchemaVersion>().Insert(new SchemaVersion { Id = 1, Version = Version });
            });
            return;
        }

        if (found != Version)
        {
            dataSource.Options.CheckpointOnDispose = false;
            throw new SchemaVersionException(databaseLabel, found < 0 ? null : found, Version, Remedy);
        }
    }

    internal static SchemaVersionException MapOpenFailure(string databaseLabel, Exception exception)
    {
        if (exception is DatabaseSchemaMismatchException or DatabaseCorruptionException)
        {
            return new SchemaVersionException(databaseLabel, found: null, Version, Remedy);
        }

        return new SchemaVersionException(databaseLabel, found: null, Version, Remedy);
    }
}
