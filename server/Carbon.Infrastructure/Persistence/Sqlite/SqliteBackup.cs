// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace Carbon.Infrastructure.Persistence.Sqlite;

/// <summary>
/// Copies a running SQLite database into a new, UTC-stamped file (<c>VACUUM INTO</c>) and keeps the newest few. A file
/// gets its name only once it is whole, and no other file of the directory is ever touched.
/// </summary>
public sealed partial class SqliteBackup
{
    private const string Prefix = "carbon-backup-";
    private const string Extension = ".db";
    private const string PartialExtension = ".tmp";

    private readonly SqliteConnectionFactory _factory;
    private readonly int _keep;
    private readonly TimeProvider _time;

    internal SqliteBackup(SqliteConnectionFactory factory, string? directory, int keep, TimeProvider time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(keep, 1);
        _factory = factory;
        _keep = keep;
        _time = time ?? throw new ArgumentNullException(nameof(time));
        this.Directory = Path.GetFullPath(directory ?? Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(new SqliteConnectionStringBuilder(factory.ConnectionString).DataSource))!,
            "backups"));
    }

    /// <summary>Where the backups go.</summary>
    public string Directory { get; }

    /// <summary>Writes a backup, removes the ones beyond the number kept and returns the new file's path.</summary>
    public async Task<string> WriteAsync(CancellationToken ct = default)
    {
        _ = System.IO.Directory.CreateDirectory(this.Directory);
        foreach (string left in System.IO.Directory.GetFiles(this.Directory, Prefix + "*" + Extension + PartialExtension))
        {
            if (NamePattern().IsMatch(Path.GetFileName(left)[..^PartialExtension.Length]))
            {
                File.Delete(left);
            }
        }

        string stamp = _time.GetUtcNow().UtcDateTime.ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture);
        string path = Path.Combine(this.Directory, Prefix + stamp + Extension);
        string partial = path + PartialExtension;
        SqliteConnection connection = await _factory.OpenAsync(ct).ConfigureAwait(false);
        await using (connection.ConfigureAwait(false))
        {
            SqliteCommand command = connection.CreateCommand();
            await using ConfiguredAsyncDisposable commandScope = command.ConfigureAwait(false);
            command.CommandText = "VACUUM INTO $path;";
            _ = command.Parameters.AddWithValue("$path", partial);
            _ = await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }

        File.Move(partial, path);
        this.Prune();
        return path;
    }

    [GeneratedRegex(@"^carbon-backup-\d{8}T\d{9}Z\.db$")]
    private static partial Regex NamePattern();

    private void Prune()
    {
        string[] files = System.IO.Directory.GetFiles(this.Directory, Prefix + "*" + Extension);
        files = Array.FindAll(files, static file => NamePattern().IsMatch(Path.GetFileName(file)));

        // The stamp makes the names sort by age.
        Array.Sort(files, StringComparer.Ordinal);
        for (int i = 0; i < files.Length - _keep; i++)
        {
            File.Delete(files[i]);
        }
    }
}
