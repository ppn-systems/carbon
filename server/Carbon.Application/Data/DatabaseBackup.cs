// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Nalix.Database.Abstractions.Primitives;

namespace Carbon.Application.Data;

/// <summary>
/// Writes an online LZ4-compressed checkpoint snapshot of the running <see cref="CarbonDatabase"/> into a UTC-stamped
/// <c>.snap</c> file and prunes older backups beyond the configured retention count (ADR-218 D4). The name ends in the
/// snapshot's sequence number: a restored copy must be called <c>snap_&lt;number&gt;.dat</c>, or it is not read.
/// </summary>
public sealed partial class DatabaseBackup
{
    private const string Prefix = "carbon-backup-";
    private const string Extension = ".snap";
    private const string PartialExtension = ".tmp";

    private readonly CarbonDatabase _database;
    private readonly int _keep;
    private readonly TimeProvider _time;

    internal DatabaseBackup(CarbonDatabase database, string? directory, int keep, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentOutOfRangeException.ThrowIfLessThan(keep, 1);
        _database = database;
        _keep = keep;
        _time = time ?? throw new ArgumentNullException(nameof(time));
        this.Directory = Path.GetFullPath(directory ?? Path.Combine(
            database.DirectoryPath ?? throw new InvalidOperationException("In-memory databases do not have a directory for backups."),
            "backups"));
    }

    /// <summary>Gets the directory where backup files are written.</summary>
    public string Directory { get; }

    /// <summary>Captures a snapshot, copies it atomically into a stamped backup file, prunes old backups, and returns the path.</summary>
    public Task<string> WriteAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        string sourceDirectory = _database.DirectoryPath
            ?? throw new InvalidOperationException("In-memory databases cannot write file backups.");

        _ = System.IO.Directory.CreateDirectory(this.Directory);
        foreach (string left in System.IO.Directory.GetFiles(this.Directory, Prefix + "*" + Extension + PartialExtension))
        {
            if (NamePattern().IsMatch(Path.GetFileName(left)[..^PartialExtension.Length]))
            {
                File.Delete(left);
            }
        }

        LogSequenceNumber lsn = _database.CreateSnapshot(pruneWalSegments: true);
        string snapshotFileName = string.Format(CultureInfo.InvariantCulture, "snap_{0:D20}.dat", lsn.Value);
        string sourcePath = Path.Combine(sourceDirectory, snapshotFileName);
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException($"Expected snapshot file '{snapshotFileName}' was not produced.", sourcePath);
        }

        string stamp = _time.GetUtcNow().UtcDateTime.ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture);
        string name = string.Format(CultureInfo.InvariantCulture, "{0}{1}-{2:D20}{3}", Prefix, stamp, lsn.Value, Extension);
        string path = Path.Combine(this.Directory, name);
        string partial = path + PartialExtension;

        try
        {
            File.Copy(sourcePath, partial, overwrite: true);
            File.Move(partial, path);
        }
        catch
        {
            if (File.Exists(partial))
            {
                File.Delete(partial);
            }

            throw;
        }

        this.Prune();
        return Task.FromResult(path);
    }

    // A name without the number is one an earlier build wrote; it still counts towards what is kept.
    [GeneratedRegex(@"^carbon-backup-\d{8}T\d{9}Z(-\d{20})?\.snap$")]
    private static partial Regex NamePattern();

    private void Prune()
    {
        string[] files = System.IO.Directory.GetFiles(this.Directory, Prefix + "*" + Extension);
        files = Array.FindAll(files, static file => NamePattern().IsMatch(Path.GetFileName(file)));
        Array.Sort(files, StringComparer.Ordinal);
        for (int i = 0; i < files.Length - _keep; i++)
        {
            File.Delete(files[i]);
        }
    }
}
