// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// CI has no PostgreSQL server, so the migration scripts are checked as text: a new database runs every one of them in
/// order, and altering a column that no earlier script created fails the whole migration.
/// </summary>
public sealed partial class PostgresSchemaScriptTests
{
    [Fact]
    public void MigrationScripts_AlterColumn_OnlyColumnsANewDatabaseHasOrThatAreGuarded()
    {
        string source = File.ReadAllText(Path.Combine(
            RepositoryRoot(), "server", "Carbon.Infrastructure", "Persistence", "Postgres", "PostgresSchemaMigrator.cs"));

        FindAltersOfMissingColumns(source).Should().BeEmpty(
            "a new database has no such column; wrap the ALTER in a DO block that checks information_schema.columns");
    }

    [Fact]
    public void FindAltersOfMissingColumns_ColumnNeverCreated_IsReportedUnlessGuarded()
    {
        const string Create = """
            CREATE TABLE IF NOT EXISTS heroes (
                id     UUID    PRIMARY KEY,
                power  INTEGER NOT NULL
            );
            ALTER TABLE heroes ADD COLUMN IF NOT EXISTS gold INTEGER;
            ALTER TABLE heroes ALTER COLUMN power TYPE BIGINT;
            ALTER TABLE heroes ALTER COLUMN gold TYPE BIGINT;
            """;
        const string Guarded = """
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM information_schema.columns WHERE table_name = 'heroes' AND column_name = 'level') THEN
                    ALTER TABLE heroes ALTER COLUMN level TYPE BIGINT;
                END IF;
            END $$;
            """;

        FindAltersOfMissingColumns(Create + Guarded).Should().BeEmpty();
        FindAltersOfMissingColumns(Create + "ALTER TABLE heroes ALTER COLUMN level TYPE BIGINT;")
            .Should().Equal("heroes.level");
    }

    /// <summary>Returns <c>table.column</c> for each altered or renamed column that nothing above it creates or checks.</summary>
    private static List<string> FindAltersOfMissingColumns(string script)
    {
        HashSet<string> columns = new(StringComparer.OrdinalIgnoreCase);
        List<string> missing = [];
        foreach (Match statement in StatementRegex().Matches(script))
        {
            string table = statement.Groups["table"].Value;
            if (statement.Groups["body"].Success)
            {
                foreach (Match column in ColumnRegex().Matches(statement.Groups["body"].Value))
                {
                    _ = columns.Add($"{table}.{column.Groups["column"].Value}");
                }
            }
            else if (statement.Groups["added"].Success)
            {
                _ = columns.Add($"{table}.{statement.Groups["added"].Value}");
            }
            else
            {
                string column = statement.Groups["altered"].Value;
                if (!columns.Contains($"{table}.{column}") && !IsGuarded(script, statement.Index, table, column))
                {
                    missing.Add($"{table}.{column}");
                }
            }
        }

        return missing;
    }

    /// <summary>Whether the statement sits in a <c>DO $$</c> block that first checks for the column.</summary>
    private static bool IsGuarded(string script, int index, string table, string column)
    {
        int start = script.LastIndexOf("DO $$", index, StringComparison.Ordinal);
        if (start < 0)
        {
            return false;
        }

        string before = script[start..index];
        return !before.Contains("END $$", StringComparison.Ordinal)
            && before.Contains("IF EXISTS", StringComparison.Ordinal)
            && before.Contains($"table_name = '{table}'", StringComparison.Ordinal)
            && before.Contains($"column_name = '{column}'", StringComparison.Ordinal);
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Carbon.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Carbon.slnx not found above the test output.");
    }

    [GeneratedRegex(
        @"CREATE TABLE (?:IF NOT EXISTS )?(?<table>\w+)\s*\((?<body>.*?)\);" +
        @"|ALTER TABLE (?<table>\w+) ADD COLUMN (?:IF NOT EXISTS )?(?<added>\w+)" +
        @"|ALTER TABLE (?<table>\w+) (?:ALTER|RENAME) COLUMN (?<altered>\w+)",
        RegexOptions.Singleline)]
    private static partial Regex StatementRegex();

    [GeneratedRegex(@"^\s*(?<column>[a-z_][a-z0-9_]*)\s", RegexOptions.Multiline)]
    private static partial Regex ColumnRegex();
}
