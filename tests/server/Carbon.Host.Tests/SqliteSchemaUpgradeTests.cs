// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence.Sqlite;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// A database created by an older build must be brought up to the current schema by <see cref="SqliteSchemaMigrator"/>.
/// Tables added to <c>0001_initial</c> after it shipped never reach such databases, so every table needs its own migration.
/// </summary>
public sealed class SqliteSchemaUpgradeTests
{
    [Fact]
    public async Task MigrateAsync_DatabaseFromBeforeVillages_CreatesTraderStockTable()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-upgrade-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath};Pooling=False");
            SqliteSchemaMigrator migrator = new(factory);
            await migrator.MigrateAsync().ConfigureAwait(true);

            // Reproduce a database created before ADR-025: every earlier migration is recorded, but trader_stock is absent.
            await ExecuteAsync(factory, "DROP TABLE trader_stock; DELETE FROM schema_migrations WHERE id = '0009_trader_stock';").ConfigureAwait(true);

            await migrator.MigrateAsync().ConfigureAwait(true);

            SqliteTraderStockStore traders = new(factory);
            await traders.SaveBatchAsync([new TraderStockRecord(TraderKey: 7, Epoch: 3, Sold: [1, 2])]).ConfigureAwait(true);
            IReadOnlyList<TraderStockRecord> loaded = await traders.LoadAllAsync().ConfigureAwait(true);
            loaded.Should().ContainSingle(s => s.TraderKey == 7 && s.Epoch == 3 && s.Sold.Length == 2);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(dbPath);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MigrateAsync_BeforeOrAfter0034And0035_CreatesTheTreasureHuntTableAndRunsTwice(bool othersFirst)
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-upgrade-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath};Pooling=False");
            SqliteSchemaMigrator migrator = new(factory);
            await migrator.MigrateAsync().ConfigureAwait(true);

            // A database that has not taken 0036 yet, with or without the two numbers other features own.
            await ExecuteAsync(factory, "DROP TABLE treasure_hunts; DELETE FROM schema_migrations WHERE id = '0036_treasure_hunt';").ConfigureAwait(true);
            if (othersFirst)
            {
                await ExecuteAsync(factory, "INSERT INTO schema_migrations (id, applied_utc) VALUES ('0034_other', 'x'), ('0035_other', 'x');").ConfigureAwait(true);
            }

            await migrator.MigrateAsync().ConfigureAwait(true);
            await migrator.MigrateAsync().ConfigureAwait(true);

            SqliteTreasureHuntStore hunts = new(factory);
            TreasureHuntRecord record = new(Guid.NewGuid(), Tier: 2, "overworld", TileX: -40, TileY: 900, CentreX: -30, CentreY: 890);
            await hunts.UpsertAsync(record).ConfigureAwait(true);
            await hunts.UpsertAsync(record with { CentreX = -31 }).ConfigureAwait(true);
            (await hunts.LoadAsync(record.CharacterId).ConfigureAwait(true)).Should().Be(record with { CentreX = -31 });
            await hunts.DeleteAsync(record.CharacterId).ConfigureAwait(true);
            (await hunts.LoadAsync(record.CharacterId).ConfigureAwait(true)).Should().BeNull();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(dbPath);
        }
    }

    private static async Task ExecuteAsync(SqliteConnectionFactory factory, string sql)
    {
        SqliteConnection conn = await factory.OpenAsync().ConfigureAwait(true);
        await using (conn.ConfigureAwait(true))
        {
#pragma warning disable CA2100 // Test-only constant SQL.
            SqliteCommand cmd = new(sql, conn);
#pragma warning restore CA2100
            await using (cmd.ConfigureAwait(true))
            {
                _ = await cmd.ExecuteNonQueryAsync().ConfigureAwait(true);
            }
        }
    }
}
