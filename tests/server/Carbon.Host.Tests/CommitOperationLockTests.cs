// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Items;
using Carbon.Contracts.Social;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Caching;
using Carbon.Infrastructure.Persistence.Postgres;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Data.Sqlite;
using Npgsql;
using SQLitePCL;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// A lost commit answer is looked up while a server database may still be committing, so commit and look-up share an
/// operation lock. CI has no PostgreSQL server: the real stores run their SQL on SQLite, which stands in for the lock
/// function and records every statement in order.
/// </summary>
public sealed class CommitOperationLockTests : IAsyncLifetime, IDisposable
{
    private const string Lock = "pg_advisory_xact_lock";

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"carbon-op-lock-{Guid.NewGuid():N}.db");
    private readonly List<string> _statements = [];
    private readonly List<(int Class, int Key)> _locks = [];
    private readonly MemoryCache _memory = new(new MemoryCacheOptions());
    private SqliteConnectionFactory _factory = null!;

    public async Task InitializeAsync()
    {
        _factory = new SqliteConnectionFactory($"Data Source={_path};Pooling=False");
        await new DatabaseSchema(_factory).EnsureAsync().ConfigureAwait(true);
    }

    public Task DisposeAsync()
    {
        this.Dispose();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _memory.Dispose();
        _factory.Dispose();
        File.Delete(_path);
    }

    [Fact]
    public async Task GuildVaultStore_CommitAndLookUp_TakeTheOperationLockBeforeAnythingElse()
    {
        SqlGuildVaultStore store = new(new LockingDatabase(this), this.Cache());
        Guid operation = Guid.NewGuid();
        GuildVaultCommit commit = new(
            operation, Guid.NewGuid(), new CharacterRecord(Guid.NewGuid(), Guid.NewGuid(), "a", 0UL, TestLooks.Human, 0f, 0f, 1f, 1f, 0, [], DateTimeOffset.UnixEpoch), [], 1, 0L, new GuildVaultLogEntry(Guid.NewGuid(), "a", GuildVaultLogKind.Donate, 0, 1L, 0L), 0L);

        // No such guild: the commit fails after its first statements.
        await FluentActions.Awaiting(() => store.CommitAsync(commit)).Should().ThrowAsync<InvalidOperationException>();
        this.AfterBegin()[0].Should().Contain(Lock);

        _statements.Clear();
        (await store.IsCommittedAsync(operation)).Should().BeFalse();
        this.AfterBegin()[0].Should().Contain(Lock);
        this.AfterBegin()[1].Should().Contain("FROM guild_vault_log WHERE op_id");
        _locks.Should().HaveCount(2).And.AllBeEquivalentTo(_locks[0]);
    }

    [Fact]
    public async Task AuctionStore_CommitAndLookUp_TakeTheOperationLockBeforeAnythingElse()
    {
        SqlAuctionStore store = new(new LockingDatabase(this), this.Cache());
        Guid operation = Guid.NewGuid();
        AuctionCommit commit = new(
            operation, AuctionRequestKind.Claim, null, new AuctionListingRecord(1L, Guid.NewGuid(), Guid.NewGuid(), "a", default, 0, 0, 1L, 0L),
            Guid.NewGuid(), Guid.NewGuid(), 0L, 0, 0L);

        (await store.CommitAsync(commit)).Should().Be(AuctionResultCode.ListingGone);
        this.AfterBegin()[0].Should().Contain(Lock);

        _statements.Clear();
        (await store.IsCommittedAsync(operation)).Should().BeFalse();
        this.AfterBegin()[0].Should().Contain(Lock);
        this.AfterBegin()[1].Should().Contain("FROM auction_listings WHERE created_op");
        _locks.Should().HaveCount(2).And.AllBeEquivalentTo(_locks[0]);
    }

    [Fact]
    public async Task OperationLockSql_PostgresStoresLockAndSqliteStoresDoNot()
    {
        await using NpgsqlDataSource source = PostgresDataSourceFactory.Create("Host=localhost;Username=u;Database=d");

        new PostgresDatabase(source).OperationLockSql.Should().Contain(Lock);
        new SqliteDatabase(_factory).OperationLockSql.Should().BeNull();
    }

    // The character cache a commit keeps right; nothing here reads it.
    private CachedCharacterStore Cache() => new(new SqlCharacterStore(new SqliteDatabase(_factory)), _memory);

    private List<string> AfterBegin() =>
        [.. _statements.SkipWhile(sql => !sql.StartsWith("BEGIN", StringComparison.Ordinal)).Skip(1)];

    private async Task<DbConnection> OpenAsync(CancellationToken ct)
    {
        SqliteConnection connection = await _factory.OpenAsync(ct).ConfigureAwait(false);
        connection.CreateFunction<int, int, int>(Lock, this.TakeLock);
        raw.sqlite3_trace(connection.Handle, (_, sql) => _statements.Add(sql), null);
        return connection;
    }

    private int TakeLock(int lockClass, int key)
    {
        _locks.Add((lockClass, key));
        return 0;
    }

    private static string PostgresSql()
    {
        using NpgsqlDataSource source = PostgresDataSourceFactory.Create("Host=localhost;Username=u;Database=d");
        return new PostgresDatabase(source).OperationLockSql;
    }

    private sealed class LockingDatabase(CommitOperationLockTests test) : SqlDatabase
    {
        public override string? OperationLockSql => PostgresSql();

        public override Task<DbConnection> OpenAsync(CancellationToken ct) => test.OpenAsync(ct);

        public override object IdValue(Guid id) => id.ToString("D");

        public override object TimeValue(DateTimeOffset value) => value.ToUnixTimeMilliseconds();

        public override Task<int> ExecuteRowsAsync(
            DbConnection conn, DbTransaction tx, string sql, IReadOnlyList<(string Name, object Value)[]> rows, CancellationToken ct) =>
            Task.FromResult(rows.Count);

        public override DateTimeOffset ReadTime(DbDataReader reader, int ordinal) => throw new NotSupportedException();

        public override string Larger(string first, string second) => throw new NotSupportedException();

        public override string InsertionOrder(string otherwise) => throw new NotSupportedException();
    }
}
