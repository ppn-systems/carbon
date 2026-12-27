// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Commands.S2C;

namespace Carbon.Contracts.Social.Commands;

/// <summary>
/// Single source of truth for the <see cref="CommandTreeChangedEvent"/> entries, <c>"name|alias1,alias2|third"</c>: the third
/// part is a <see cref="CommandShape"/> (<c>=…</c>) or, for a mod's command, its description (<c>#…</c>) (ADR-132).
/// </summary>
public static class CommandTreeWireCodec
{
    private const char NoteMarker = '#';

    /// <summary>Encodes a command and its shape.</summary>
    public static string Encode(string name, ReadOnlySpan<string> aliases, CommandShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        return Join(name, aliases, CommandShapeText.Write(shape));
    }

    /// <summary>Encodes a command that is described and takes no shape; <paramref name="note"/> is never read as one.</summary>
    public static string EncodeNote(string name, ReadOnlySpan<string> aliases, string note) =>
        Join(name, aliases, NoteMarker + note);

    /// <summary>
    /// Decodes one entry. <paramref name="shape"/> is <see langword="null"/> for a described command and for a third
    /// part that cannot be read; an entry without a third part takes nothing.
    /// </summary>
    public static bool TryDecode(
        string? wireEntry,
        out string name,
        out string[] aliases,
        out CommandShape? shape,
        out string note)
    {
        name = string.Empty;
        aliases = [];
        shape = null;
        note = string.Empty;
        if (string.IsNullOrWhiteSpace(wireEntry))
        {
            return false;
        }

        string[] parts = wireEntry.Split('|', 3);
        name = parts[0].Trim().ToLowerInvariant();
        if (name.Length == 0)
        {
            return false;
        }

        if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[1]))
        {
            aliases = parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            for (int i = 0; i < aliases.Length; i++)
            {
                aliases[i] = aliases[i].ToLowerInvariant();
            }
        }

        if (parts.Length < 3)
        {
            shape = CommandShape.Bare;
        }
        else if (parts[2].Length > 0 && parts[2][0] == NoteMarker)
        {
            note = parts[2][1..].Trim();
        }
        else
        {
            _ = CommandShapeText.TryRead(parts[2], out shape);
        }

        return true;
    }

    private static string Join(string name, ReadOnlySpan<string> aliases, string third)
    {
        ArgumentNullException.ThrowIfNull(name);
        string aliasCsv = aliases.IsEmpty ? string.Empty : string.Join(',', aliases.ToArray());
        // A name is the only part another author writes freely; with a separator in it, the rest would be read as a shape.
        return $"{name.Replace("|", string.Empty, StringComparison.Ordinal)}|{aliasCsv}|{third}";
    }
}
