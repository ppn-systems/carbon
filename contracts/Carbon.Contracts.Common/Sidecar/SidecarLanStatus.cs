// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Contracts.Common.Sidecar;

/// <summary>
/// The line a local world writes on <c>stdout</c> about its door (ADR-203 D1), so that the menu shows what is, not what
/// was asked: <c>CARBON_LAN open a,b</c> with the guests who are in, or <c>CARBON_LAN closed</c>.
/// </summary>
public static class SidecarLanStatus
{
    private const string Prefix = "CARBON_LAN ";
    private const string Open = "open";
    private const string Closed = "closed";

    /// <summary>Formats the line. An account name holds no space and no comma.</summary>
    public static string Format(bool open, IReadOnlyList<string> guests)
    {
        ArgumentNullException.ThrowIfNull(guests);
        if (!open)
        {
            return Prefix + Closed;
        }

        return guests.Count == 0 ? Prefix + Open : $"{Prefix}{Open} {string.Join(',', guests)}";
    }

    /// <summary>Reads a line of the local world's output; <see langword="false"/> for every other line.</summary>
    public static bool TryParse(string? line, out bool open, out IReadOnlyList<string> guests)
    {
        open = false;
        guests = [];
        if (line is null || !line.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return false;
        }

        string rest = line[Prefix.Length..].Trim();
        if (string.Equals(rest, Closed, StringComparison.Ordinal))
        {
            return true;
        }

        int space = rest.IndexOf(' ', StringComparison.Ordinal);
        if (!string.Equals(space < 0 ? rest : rest[..space], Open, StringComparison.Ordinal))
        {
            return false;
        }

        open = true;
        if (space >= 0)
        {
            guests = rest[(space + 1)..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        return true;
    }
}
