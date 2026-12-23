// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Infrastructure.Persistence.Sqlite;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Migration <c>0037_tower_progress</c> and the SQLite store (ADR-095 D8).</summary>
public sealed class SqliteTowerStoreTests
{
    [Fact]
    public async Task Progress_KeepsTheHighestFloor_AndAClaimIsTakenOncePerWeek()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-tower-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new SqliteSchemaMigrator(factory).MigrateAsync().ConfigureAwait(true);
            SqliteTowerStore store = new(factory);
            Guid character = Guid.NewGuid();

            (await store.LoadAsync(character).ConfigureAwait(true)).Should().Be(default(TowerProgressRecord));
            await store.SaveHighestFloorAsync(character, 12).ConfigureAwait(true);
            await store.SaveHighestFloorAsync(character, 3).ConfigureAwait(true);
            (await store.LoadAsync(character).ConfigureAwait(true)).HighestFloor.Should().Be(12);

            bool[] both = await Task.WhenAll(store.TryClaimAsync(character, 10, 1), store.TryClaimAsync(character, 10, 1)).ConfigureAwait(true);
            both.Count(claimed => claimed).Should().Be(1);
            (await store.TryClaimAsync(character, 10, 2).ConfigureAwait(true)).Should().BeTrue();
            (await store.LoadAsync(character).ConfigureAwait(true)).ClaimedIn(10).Should().Be(3);
            await store.ReleaseClaimAsync(character, 10, 1).ConfigureAwait(true);
            (await store.LoadAsync(character).ConfigureAwait(true)).ClaimedIn(10).Should().Be(2);
            (await store.TryClaimAsync(character, 11, 2).ConfigureAwait(true)).Should().BeTrue("a new week");
            (await store.LoadAsync(character).ConfigureAwait(true)).Should().Be(new TowerProgressRecord(12, 11, 2));
            (await store.TryClaimAsync(character, 10, 4).ConfigureAwait(true)).Should().BeFalse("the week only moves forward");
            (await store.LoadAsync(character).ConfigureAwait(true)).Should().Be(new TowerProgressRecord(12, 11, 2));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(dbPath);
        }
    }
}
