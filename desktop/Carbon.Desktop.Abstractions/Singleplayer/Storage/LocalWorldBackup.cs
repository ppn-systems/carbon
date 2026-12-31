// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace Carbon.Desktop.Abstractions.Singleplayer.Storage;

/// <summary>
/// Writes a zip backup of a local world (<c>world.ini</c> and <c>db/</c> files when present)
/// into <c>world-backups/&lt;world id&gt;/</c> beside the worlds folder (D1–D6).
/// </summary>
public sealed partial class LocalWorldBackup
{
    private const string BackupRootFolderName = "world-backups";
    private const string MetadataFileName = "world.ini";
    private const string DatabaseDirectoryName = "db";
    private const string ManualPrefix = "manual-";
    private const string AutomaticPrefix = "auto-";
    private const string ArchiveExtension = ".zip";
    private const string PartialExtension = ".tmp";
    private const int DefaultAutomaticKeepCount = 5;

    private readonly TimeProvider _time;
    private readonly int _automaticKeepCount;

    /// <summary>Initializes a new instance of the <see cref="LocalWorldBackup"/> class.</summary>
    /// <param name="time">Optional clock (defaults to <see cref="TimeProvider.System"/>).</param>
    public LocalWorldBackup(TimeProvider? time = null)
        : this(time, DefaultAutomaticKeepCount)
    {
    }

    internal LocalWorldBackup(TimeProvider? time, int automaticKeepCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(automaticKeepCount, 1);
        _time = time ?? TimeProvider.System;
        _automaticKeepCount = automaticKeepCount;
    }

    /// <summary>Returns the backup directory (<c>world-backups/&lt;world id&gt;</c>) beside the worlds folder.</summary>
    public static string DirectoryFor(LocalWorldEntry world)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentException.ThrowIfNullOrWhiteSpace(world.WorldDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(world.Id);

        string trimmedWorldDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(world.WorldDirectory));
        string? worldsRoot = Path.GetDirectoryName(trimmedWorldDir);
        string baseDir = string.IsNullOrEmpty(worldsRoot)
            ? trimmedWorldDir
            : (Path.GetDirectoryName(worldsRoot) ?? worldsRoot);
        return Path.Combine(baseDir, BackupRootFolderName, world.Id);
    }

    /// <summary>
    /// Writes a backup zip of <paramref name="world"/> and returns its path. When <paramref name="automatic"/> is
    /// <see langword="true"/>, keeps only the newest automatic backups and leaves manual backups untouched.
    /// </summary>
    /// <exception cref="LocalWorldInUseException">Thrown when a host currently holds the world's lock file.</exception>
    public string Write(LocalWorldEntry world, bool automatic = false)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (LocalWorldLock.IsHeld(world.WorldDirectory))
        {
            throw new LocalWorldInUseException();
        }

        string iniPath = Path.Combine(world.WorldDirectory, MetadataFileName);
        if (!File.Exists(iniPath))
        {
            throw new FileNotFoundException($"World metadata '{MetadataFileName}' was not found.", iniPath);
        }

        string backupDir = DirectoryFor(world);
        _ = Directory.CreateDirectory(backupDir);
        CleanupPartials(backupDir);

        string stamp = _time.GetUtcNow().UtcDateTime.ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture);
        string prefix = automatic ? AutomaticPrefix : ManualPrefix;
        string path = UniqueArchivePath(backupDir, prefix, stamp);
        string partial = path + PartialExtension;

        try
        {
            using (FileStream stream = new(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (ZipArchive archive = new(stream, ZipArchiveMode.Create, leaveOpen: false))
            {
                AddFile(archive, iniPath, $"{world.Id}/{MetadataFileName}");
                if (Directory.Exists(world.DatabaseDirectory))
                {
                    foreach (string file in Directory.EnumerateFiles(world.DatabaseDirectory, "*", SearchOption.AllDirectories))
                    {
                        if (file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) ||
                            file.EndsWith(".lock", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        string relativePath = Path.GetRelativePath(world.DatabaseDirectory, file).Replace('\\', '/');
                        AddFile(archive, file, $"{world.Id}/{DatabaseDirectoryName}/{relativePath}");
                    }
                }
            }

            File.Move(partial, path);
        }
        catch
        {
            TryDeleteFile(partial);
            throw;
        }

        if (automatic)
        {
            this.PruneAutomatic(backupDir);
        }

        return path;
    }

    [GeneratedRegex(@"^auto-\d{8}T\d{9}Z(?:-\d+)?\.zip$")]
    private static partial Regex AutomaticNamePattern();

    [GeneratedRegex(@"^(?:auto|manual)-\d{8}T\d{9}Z(?:-\d+)?\.zip\.tmp$")]
    private static partial Regex PartialNamePattern();

    private static string UniqueArchivePath(string backupDir, string prefix, string stamp)
    {
        string candidate = Path.Combine(backupDir, prefix + stamp + ArchiveExtension);
        int suffix = 2;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(backupDir, $"{prefix}{stamp}-{suffix.ToString(CultureInfo.InvariantCulture)}{ArchiveExtension}");
            suffix++;
        }

        return candidate;
    }

    private static void AddFile(ZipArchive archive, string sourcePath, string entryName)
    {
        ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using FileStream source = new(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using Stream destination = entry.Open();
        source.CopyTo(destination);
    }

    private static void CleanupPartials(string backupDir)
    {
        foreach (string left in Directory.GetFiles(backupDir, "*" + ArchiveExtension + PartialExtension))
        {
            if (PartialNamePattern().IsMatch(Path.GetFileName(left)))
            {
                TryDeleteFile(left);
            }
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private void PruneAutomatic(string backupDir)
    {
        string[] files = Directory.GetFiles(backupDir, AutomaticPrefix + "*" + ArchiveExtension);
        files = Array.FindAll(files, static file => AutomaticNamePattern().IsMatch(Path.GetFileName(file)));
        Array.Sort(files, StringComparer.Ordinal);
        for (int i = 0; i < files.Length - _automaticKeepCount; i++)
        {
            File.Delete(files[i]);
        }
    }
}
