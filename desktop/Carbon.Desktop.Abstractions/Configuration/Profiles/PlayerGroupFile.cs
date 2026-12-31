// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Configuration.Ini;

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>
/// A player's file of one fact per line, read into groups and written one group at a time: a save replaces the lines of
/// that group and leaves every other usable line as it stands in the file.
/// </summary>
/// <param name="path">The file; <see langword="null"/> for groups that are kept in memory only.</param>
/// <param name="diagnostics">Told about every unusable line, by number and never by content.</param>
/// <param name="schema">New instances of every group the file may hold, to judge the lines at a save.</param>
/// <param name="header">The comment a new file starts with.</param>
internal sealed class PlayerGroupFile(string? path, TextWriter? diagnostics, Func<IPlayerFileGroup[]> schema, string header)
{
    private readonly PlayerIniFile? _file = string.IsNullOrWhiteSpace(path) ? null : new PlayerIniFile(path, diagnostics);
    private readonly TextWriter _diagnostics = diagnostics ?? Console.Error;
    private bool _missed;

    /// <summary>Fills <paramref name="groups"/> with what the file holds; they keep their defaults where it says nothing usable.</summary>
    public void Load(params IPlayerFileGroup[] groups)
    {
        if (_file is null)
        {
            return;
        }

        try
        {
            foreach ((PlayerLine line, _, bool usable) in Judge(_file.ReadLines() ?? [], groups))
            {
                if (!usable)
                {
                    _diagnostics.WriteLine($"[Files] {Path.GetFileName(path)}:{line.Number}: {(line.IsBroken ? "line" : "entry")} skipped");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _diagnostics.WriteLine($"[Files] {Path.GetFileName(path)} cannot be read, using the defaults: {ex.Message}");
            _missed = true;
        }
    }

    /// <summary>
    /// Writes the lines of <paramref name="group"/>. Unusable lines go with the save and stand in the <c>.bak</c> copy; a
    /// file that cannot be opened is left as it is.
    /// </summary>
    /// <returns><see langword="false"/> when the file could not be written.</returns>
    public bool Save(IPlayerFileGroup group) => this.Replace(group, name: null);

    /// <summary>
    /// Writes the line <paramref name="name"/> of <paramref name="group"/> as <see cref="Save(IPlayerFileGroup)"/> writes all
    /// of them, or removes it when the group has none; the group's other lines stay as they stand in the file.
    /// </summary>
    public void Save(IPlayerFileGroup group, string name) => _ = this.Replace(group, name);

    private bool Replace(IPlayerFileGroup group, string? name)
    {
        ArgumentNullException.ThrowIfNull(group);
        if (_file is null)
        {
            return true;
        }

        try
        {
            List<PlayerLine>? old = _file.ReadLines();
            List<string> lines = old is null ? [header] : [];
            int at = -1;
            bool unusable = false;
            foreach ((PlayerLine line, string? prefix, bool usable) in Judge(old ?? [], schema()))
            {
                unusable |= !usable;
                bool replaced = prefix == group.Prefix &&
                    (name is null || line.Key.AsSpan(prefix.Length + 1).Equals(name, StringComparison.OrdinalIgnoreCase));
                if (usable && replaced)
                {
                    at = at < 0 ? lines.Count : at;
                }
                else if (usable)
                {
                    lines.Add(line.Text);
                }
            }

            List<string> own = [];
            foreach ((string entry, string value) in group.Entries())
            {
                if (name is null || string.Equals(entry, name, StringComparison.Ordinal))
                {
                    own.Add($"{group.Prefix}.{entry} = {IniDocument.Escape(value)}");
                }
            }

            lines.InsertRange(at < 0 ? lines.Count : at, own);

            // A file that was never read is kept aside also when every line of it can be used.
            _file.Write(lines, keepCopy: unusable || _missed);
            _missed = false;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _diagnostics.WriteLine($"[Files] {Path.GetFileName(path)} not saved: {ex.Message}");
            return false;
        }
    }

    // Each line with its group and whether it can be used; of two lines with one key the first counts.
    private static IEnumerable<(PlayerLine Line, string? Prefix, bool Usable)> Judge(List<PlayerLine> lines, IPlayerFileGroup[] groups)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (PlayerLine line in lines)
        {
            if (line.Key is not { } key)
            {
                yield return (line, null, !line.IsBroken);
                continue;
            }

            int dot = key.IndexOf('.', StringComparison.Ordinal);
            IPlayerFileGroup? group = dot < 0 ? null : Array.Find(groups, g => key.AsSpan(0, dot).SequenceEqual(g.Prefix));
            yield return (line, group?.Prefix, group is not null && seen.Add(key) && group.TryRead(key[(dot + 1)..], line.Value));
        }
    }
}
