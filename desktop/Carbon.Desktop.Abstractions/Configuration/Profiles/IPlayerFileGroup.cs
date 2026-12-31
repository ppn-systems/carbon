// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.Configuration.Profiles;

/// <summary>
/// The facts of a player's file that belong together. In the file each stands on a line of its own,
/// <c>prefix.name = value</c>, and a group reads, checks and writes only its own lines.
/// </summary>
public interface IPlayerFileGroup
{
    /// <summary>Gets the first part of the group's keys, the one before the first dot.</summary>
    string Prefix { get; }

    /// <summary>
    /// Takes one line. <see langword="false"/> when the group has no such name or cannot use the value: the line is then
    /// reported, and the fact keeps its default.
    /// </summary>
    bool TryRead(string name, string value);

    /// <summary>The group's lines as they are now, a name without the prefix and a value not yet escaped.</summary>
    IEnumerable<(string Name, string Value)> Entries();
}
