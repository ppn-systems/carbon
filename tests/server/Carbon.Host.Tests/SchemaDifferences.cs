// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Carbon.Host.Tests;

/// <summary>
/// The columns in which the two recorded schemas differ beyond the words of their dialects: the kind, whether null is
/// allowed and the default. A default in another spelling is the same default, and SQLite does not record that a key
/// column allows no null.
/// </summary>
internal static partial class SchemaDifferences
{
    // The same kind of column in SQLite's words and in PostgreSQL's: an id, text, a plain or large number, a yes or no,
    // bytes and a real number.
    private static readonly HashSet<(string Sqlite, string Postgres)> s_sameKind =
    [
        ("TEXT", "uuid"), ("TEXT", "text"),
        ("INTEGER", "int4"), ("INTEGER", "int8"), ("INTEGER", "bool"),
        ("BIGINT", "int8"),
        ("BLOB", "bytea"),
        ("REAL", "float4"),
    ];

    public static IReadOnlyList<string> Between(IReadOnlyList<string> sqlite, IReadOnlyList<string> postgres)
    {
        Dictionary<string, Column> first = Columns(sqlite);
        Dictionary<string, Column> second = Columns(postgres);
        List<string> differences = [];
        foreach (string name in first.Keys.Union(second.Keys).Order(StringComparer.Ordinal))
        {
            if (!first.TryGetValue(name, out Column? a) || !second.TryGetValue(name, out Column? b))
            {
                differences.Add($"{name}: only in one");
                continue;
            }

            if (!s_sameKind.Contains((a.Kind, b.Kind)))
            {
                differences.Add($"{name}: kind {a.Kind} / {b.Kind}");
            }

            if (a.NotNull != b.NotNull && !a.Key)
            {
                differences.Add($"{name}: null {(a.NotNull ? "refused" : "allowed")} / {(b.NotNull ? "refused" : "allowed")}");
            }

            if (Spelled(a.Default) != Spelled(b.Default))
            {
                differences.Add($"{name}: default {a.Default ?? "none"} / {b.Default ?? "none"}");
            }
        }

        return differences;
    }

    private static Dictionary<string, Column> Columns(IReadOnlyList<string> lines) => lines
        .Select(line => ColumnRegex().Match(line))
        .Where(match => match.Success)
        .ToDictionary(
            match => match.Groups["name"].Value,
            match => new Column(
                match.Groups["kind"].Value,
                match.Groups["notNull"].Success,
                match.Groups["default"].Success ? match.Groups["default"].Value : null,
                match.Groups["key"].Success),
            StringComparer.Ordinal);

    // One spelling for what PostgreSQL writes with a cast or a word and SQLite writes plainly.
    private static string? Spelled(string? value)
    {
        if (value is null)
        {
            return null;
        }

        string plain = CastRegex().Replace(value, string.Empty);
        return plain switch
        {
            "false" or "FALSE" => "0",
            "true" or "TRUE" => "1",
            "'\\x'" => "X''",
            "'-1'" => "-1",
            _ => plain,
        };
    }

    [GeneratedRegex(@"^column (?<name>\S+) (?<kind>[^ (]+)(\(\d+\))?(?<notNull> not null)?( default (?<default>.+?))?(?<key> key \d+)?$")]
    private static partial Regex ColumnRegex();

    [GeneratedRegex(@"::[a-z ]+$")]
    private static partial Regex CastRegex();

    private sealed record Column(string Kind, bool NotNull, string? Default, bool Key);
}
