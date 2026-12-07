// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop.Abstractions.Singleplayer;

/// <summary>
/// Stores each singleplayer world in <c>&lt;root&gt;/&lt;slug&gt;/world.ini</c> alongside its SQLite <c>world.db</c> (ADR-064).
/// Uses INI serialization for Native-AOT safety without reflection.
/// </summary>
public sealed class FileLocalWorldStore : ILocalWorldStore
{
    private const string MetadataFileName = "world.ini";
    private const string DatabaseFileName = "world.db";
    private const int CurrentGeneratorVersion = 1;

    private static readonly UTF8Encoding s_utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly SearchValues<char> s_invalidFileNameChars = SearchValues.Create(Path.GetInvalidFileNameChars());

    private readonly string _rootDirectory;
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="FileLocalWorldStore"/> class.</summary>
    /// <param name="rootDirectory">Root worlds directory (see <see cref="DesktopOptions.WorldsDirectory"/>).</param>
    /// <param name="time">Optional clock (defaults to <see cref="TimeProvider.System"/>).</param>
    public FileLocalWorldStore(string rootDirectory, TimeProvider? time = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        _rootDirectory = Path.GetFullPath(rootDirectory);
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Gets the root worlds directory path.</summary>
    public string RootDirectory => _rootDirectory;

    /// <inheritdoc/>
    public IReadOnlyList<LocalWorldEntry> List()
    {
        if (!Directory.Exists(_rootDirectory))
        {
            return [];
        }

        List<LocalWorldEntry> worlds = [];
        foreach (string dir in Directory.EnumerateDirectories(_rootDirectory))
        {
            string id = Path.GetFileName(dir);
            if (!IsSafeFolderName(id))
            {
                continue;
            }

            string iniPath = Path.Combine(dir, MetadataFileName);
            if (!File.Exists(iniPath))
            {
                continue;
            }

            if (TryReadEntry(id, dir, iniPath, out LocalWorldEntry? entry) && entry is not null)
            {
                worlds.Add(entry);
            }
        }

        worlds.Sort(static (a, b) =>
        {
            int byPlayed = b.LastPlayedUtc.CompareTo(a.LastPlayedUtc);
            return byPlayed != 0 ? byPlayed : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });
        return worlds;
    }

    /// <inheritdoc/>
    public LocalWorldEntry Create(string name, ulong seed, bool allowCheats = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        string trimmedName = name.Trim();
        if (trimmedName.Length > 48)
        {
            trimmedName = trimmedName[..48];
        }

        _ = Directory.CreateDirectory(_rootDirectory);
        string id = this.AllocateUniqueSlug(trimmedName);
        string worldDir = Path.Combine(_rootDirectory, id);
        _ = Directory.CreateDirectory(worldDir);

        DateTimeOffset now = _time.GetUtcNow();
        LocalWorldEntry entry = new(
            id,
            trimmedName,
            seed,
            now,
            now,
            worldDir,
            Path.Combine(worldDir, DatabaseFileName),
            CurrentGeneratorVersion,
            allowCheats,
            CheatsUsed: allowCheats);

        WriteMetadata(Path.Combine(worldDir, MetadataFileName), entry);
        return entry;
    }

    /// <inheritdoc/>
    public LocalWorldEntry TouchLastPlayed(string id)
    {
        string worldDir = this.ResolveSafeWorldDirectory(id);
        string iniPath = Path.Combine(worldDir, MetadataFileName);
        if (!File.Exists(iniPath) || !TryReadEntry(id, worldDir, iniPath, out LocalWorldEntry? existing) || existing is null)
        {
            throw new DirectoryNotFoundException($"Local world '{id}' metadata was not found.");
        }

        LocalWorldEntry updated = existing with { LastPlayedUtc = _time.GetUtcNow() };
        WriteMetadata(iniPath, updated);
        return updated;
    }

    /// <inheritdoc/>
    public LocalWorldEntry Rename(string id, string newName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newName);
        string trimmedName = newName.Trim();
        if (trimmedName.Length > 48)
        {
            trimmedName = trimmedName[..48];
        }

        string worldDir = this.ResolveSafeWorldDirectory(id);
        string iniPath = Path.Combine(worldDir, MetadataFileName);
        if (!File.Exists(iniPath) || !TryReadEntry(id, worldDir, iniPath, out LocalWorldEntry? existing) || existing is null)
        {
            throw new DirectoryNotFoundException($"Local world '{id}' metadata was not found.");
        }

        LocalWorldEntry updated = existing with { Name = trimmedName };
        WriteMetadata(iniPath, updated);
        return updated;
    }

    /// <inheritdoc/>
    public LocalWorldEntry Update(string id, string newName, bool allowCheats)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newName);
        string trimmedName = newName.Trim();
        if (trimmedName.Length > 48)
        {
            trimmedName = trimmedName[..48];
        }

        string worldDir = this.ResolveSafeWorldDirectory(id);
        string iniPath = Path.Combine(worldDir, MetadataFileName);
        if (!File.Exists(iniPath) || !TryReadEntry(id, worldDir, iniPath, out LocalWorldEntry? existing) || existing is null)
        {
            throw new DirectoryNotFoundException($"Local world '{id}' metadata was not found.");
        }

        LocalWorldEntry updated = existing with
        {
            Name = trimmedName,
            AllowCheats = allowCheats,
            CheatsUsed = existing.CheatsUsed || allowCheats,
        };
        WriteMetadata(iniPath, updated);
        return updated;
    }

    /// <inheritdoc/>
    public bool Delete(string id)
    {
        if (!IsSafeFolderName(id))
        {
            return false;
        }

        string worldDir = this.ResolveSafeWorldDirectory(id);
        if (!Directory.Exists(worldDir))
        {
            return false;
        }

        Directory.Delete(worldDir, recursive: true);
        return true;
    }

    private string ResolveSafeWorldDirectory(string id)
    {
        if (!IsSafeFolderName(id))
        {
            throw new ArgumentException("Invalid world identifier.", nameof(id));
        }

        string candidate = Path.GetFullPath(Path.Combine(_rootDirectory, id));
        string rootWithSep = _rootDirectory.EndsWith(Path.DirectorySeparatorChar)
            ? _rootDirectory
            : _rootDirectory + Path.DirectorySeparatorChar;
        if (!candidate.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("World identifier resolves outside worlds root.", nameof(id));
        }

        return candidate;
    }

    private string AllocateUniqueSlug(string name)
    {
        string baseSlug = WorldSlug.Normalize(name);
        string candidate = baseSlug;
        int suffix = 2;
        while (Directory.Exists(Path.Combine(_rootDirectory, candidate)))
        {
            candidate = $"{baseSlug}-{suffix.ToString(CultureInfo.InvariantCulture)}";
            suffix++;
        }

        return candidate;
    }

    private static bool TryReadEntry(string id, string worldDir, string iniPath, out LocalWorldEntry? entry)
    {
        entry = null;
        try
        {
            IniDocument doc = IniDocument.Load(iniPath);
            if (!doc.TryGetValue("world.name", out string name) || string.IsNullOrWhiteSpace(name) ||
                !doc.TryGetValue("world.seed", out string seedText) ||
                !ulong.TryParse(seedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong seed) ||
                !doc.TryGetValue("world.created_utc", out string createdText) ||
                !long.TryParse(createdText, NumberStyles.Integer, CultureInfo.InvariantCulture, out long createdUnix) ||
                !doc.TryGetValue("world.last_played_utc", out string playedText) ||
                !long.TryParse(playedText, NumberStyles.Integer, CultureInfo.InvariantCulture, out long playedUnix))
            {
                return false;
            }

            int genVersion = doc.TryGetValue("world.generator_version", out string verText) &&
                int.TryParse(verText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedVer) &&
                parsedVer > 0
                ? parsedVer
                : CurrentGeneratorVersion;

            bool allowCheats = doc.TryGetValue("world.allow_cheats", out string cheatsText) &&
                IsTruthyIniValue(cheatsText);

            bool cheatsUsed = allowCheats ||
                (doc.TryGetValue("world.cheats_used", out string usedText) && IsTruthyIniValue(usedText));

            entry = new LocalWorldEntry(
                id,
                name,
                seed,
                DateTimeOffset.FromUnixTimeSeconds(createdUnix),
                DateTimeOffset.FromUnixTimeSeconds(playedUnix),
                worldDir,
                Path.Combine(worldDir, DatabaseFileName),
                genVersion,
                allowCheats,
                cheatsUsed);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or IniFormatException or ArgumentOutOfRangeException)
        {
            Console.Error.WriteLine($"[Worlds] Ignoring unreadable world '{id}': {ex.Message}");
            return false;
        }
    }

    private static void WriteMetadata(string iniPath, LocalWorldEntry entry)
    {
        string text = string.Join(
            '\n',
            "; Carbon singleplayer world metadata (ADR-064)",
            "[world]",
            $"name = {IniDocument.Escape(entry.Name)}",
            $"seed = {entry.Seed.ToString(CultureInfo.InvariantCulture)}",
            $"created_utc = {entry.CreatedUtc.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)}",
            $"last_played_utc = {entry.LastPlayedUtc.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)}",
            $"generator_version = {entry.GeneratorVersion.ToString(CultureInfo.InvariantCulture)}",
            $"allow_cheats = {(entry.AllowCheats ? "true" : "false")}",
            $"cheats_used = {(entry.CheatsUsed ? "true" : "false")}",
            string.Empty);

        string temp = iniPath + ".tmp";
        File.WriteAllText(temp, text, s_utf8NoBom);
        File.Move(temp, iniPath, overwrite: true);
    }

    private static bool IsTruthyIniValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string trimmed = value.Trim();
        return string.Equals(trimmed, "true", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trimmed, "1", StringComparison.Ordinal);
    }

    private static bool IsSafeFolderName(string? id)
    {
        if (string.IsNullOrWhiteSpace(id) || id is "." or "..")
        {
            return false;
        }

        ReadOnlySpan<char> span = id.AsSpan();
        return !span.ContainsAny('/', '\\') && !span.ContainsAny(s_invalidFileNameChars);
    }
}
