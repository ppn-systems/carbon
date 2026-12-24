// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace Carbon.Host.Tests;

/// <summary>
/// The tables, columns, defaults, keys, constraints and indexes of a database, one line each and sorted, read back from
/// the database itself. The order of columns is left out: no statement of the stores depends on it.
/// </summary>
internal static partial class SchemaDescription
{
    private const string PostgresSql = """
        SELECT 'column ' || table_name || '.' || column_name || ' ' || udt_name
               || COALESCE('(' || character_maximum_length || ')', '')
               || CASE WHEN is_nullable = 'NO' THEN ' not null' ELSE '' END
               || COALESCE(' default ' || column_default, '')
          FROM information_schema.columns
         WHERE table_schema = 'public' AND table_name NOT IN ('schema_migrations', 'schema_version')
        UNION ALL
        SELECT 'constraint ' || c.relname || ' ' || k.conname || ' ' || pg_get_constraintdef(k.oid)
          FROM pg_constraint k JOIN pg_class c ON c.oid = k.conrelid
         WHERE c.relnamespace = 'public'::regnamespace AND c.relname NOT IN ('schema_migrations', 'schema_version')
        UNION ALL
        SELECT 'index ' || indexdef
          FROM pg_indexes
         WHERE schemaname = 'public' AND tablename NOT IN ('schema_migrations', 'schema_version');
        """;

    public static async Task<IReadOnlyList<string>> ReadAsync(TestDatabase database)
    {
        using DbConnection connection = database.Provider == DatabaseProvider.Sqlite
            ? new SqliteConnection(database.ConnectionString + ";Pooling=False")
            : new NpgsqlConnection(new NpgsqlConnectionStringBuilder(database.ConnectionString) { Pooling = false }.ConnectionString);
        await connection.OpenAsync().ConfigureAwait(true);

        List<string> lines = database.Provider == DatabaseProvider.Sqlite
            ? await ReadSqliteAsync(connection).ConfigureAwait(true)
            : (await RowsAsync(connection, PostgresSql).ConfigureAwait(true)).ConvertAll(row => row[0]);
        lines.Sort(StringComparer.Ordinal);
        return lines;
    }

    private static async Task<List<string>> ReadSqliteAsync(DbConnection connection)
    {
        List<string> lines = [];
        List<string[]> tables = await RowsAsync(connection,
            "SELECT name, sql FROM sqlite_master WHERE type = 'table' AND name NOT IN ('schema_migrations', 'schema_version');")
            .ConfigureAwait(true);
        foreach (string[] table in tables)
        {
            string name = table[0];
            foreach (string[] column in await RowsAsync(connection,
                $"SELECT name, type, \"notnull\", dflt_value, pk FROM pragma_table_info('{name}');").ConfigureAwait(true))
            {
                string notNull = column[2] == "1" ? " not null" : string.Empty;
                string fallback = column[3].Length > 0 ? " default " + column[3] : string.Empty;
                string key = column[4] == "0" ? string.Empty : " key " + column[4];
                lines.Add($"column {name}.{column[0]} {column[1]}{notNull}{fallback}{key}");
            }

            foreach (string[] key in await RowsAsync(connection,
                $"SELECT \"table\", \"from\", \"to\", on_delete, on_update FROM pragma_foreign_key_list('{name}');").ConfigureAwait(true))
            {
                lines.Add($"foreign {name}.{key[1]} -> {key[0]}.{key[2]} on delete {key[3]} on update {key[4]}");
            }

            foreach (Match check in CheckRegex().Matches(table[1]))
            {
                lines.Add($"check {name} {check.Value}");
            }

            foreach (string[] index in await RowsAsync(connection,
                $"SELECT name, \"unique\", origin, partial FROM pragma_index_list('{name}');").ConfigureAwait(true))
            {
                List<string> columns = (await RowsAsync(connection,
                    $"SELECT name, \"desc\" FROM pragma_index_xinfo('{index[0]}') WHERE key = 1 ORDER BY seqno;").ConfigureAwait(true))
                    .ConvertAll(row => (row[0].Length > 0 ? row[0] : "<expression>") + (row[1] == "1" ? " desc" : string.Empty));
                List<string[]> sql = await RowsAsync(connection,
                    $"SELECT sql FROM sqlite_master WHERE type = 'index' AND name = '{index[0]}';").ConfigureAwait(true);
                string statement = sql[0][0].Length > 0 ? " : " + SpaceRegex().Replace(sql[0][0], " ") : string.Empty;
                string named = sql[0][0].Length > 0 ? index[0] : "(implicit)";
                lines.Add($"index {name} {named} unique={index[1]} origin={index[2]} partial={index[3]} ({string.Join(", ", columns)}){statement}");
            }
        }

        List<string[]> others = await RowsAsync(connection, "SELECT type, name FROM sqlite_master WHERE type NOT IN ('table', 'index');")
            .ConfigureAwait(true);
        lines.AddRange(others.Select(other => $"{other[0]} {other[1]}"));
        return lines;
    }

    private static async Task<List<string[]>> RowsAsync(DbConnection connection, string sql)
    {
        using DbCommand command = connection.CreateCommand();
        command.CommandText = sql;
        using DbDataReader reader = await command.ExecuteReaderAsync().ConfigureAwait(true);
        List<string[]> rows = [];
        while (await reader.ReadAsync().ConfigureAwait(true))
        {
            string[] row = new string[reader.FieldCount];
            for (int i = 0; i < row.Length; i++)
            {
                row[i] = Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture) ?? string.Empty;
            }

            rows.Add(row);
        }

        return rows;
    }

    [GeneratedRegex(@"CHECK\s*\([^)]*\)")]
    private static partial Regex CheckRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpaceRegex();
}
