// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Mail;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// A server with mail (ADR-110) on a real database: SQLite, and PostgreSQL when <c>CARBON_TEST_POSTGRES</c> holds the
/// connection string of a server whose user may create databases.
/// </summary>
internal sealed class MailFixture : IDisposable
{
    private const int MailboxTileX = -5;
    private const int MailboxTileY = 2;

    private readonly Dictionary<string, ulong> _online = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CharacterRecord> _records = new(StringComparer.Ordinal);
    private bool _ownsDatabase;

    private MailFixture()
    {
    }

    public static TheoryData<DatabaseProvider> Providers
    {
        get
        {
            TheoryData<DatabaseProvider> providers = new() { DatabaseProvider.Sqlite };
            if (PostgresServer is not null)
            {
                providers.Add(DatabaseProvider.Postgres);
            }

            return providers;
        }
    }

    private static string? PostgresServer => Environment.GetEnvironmentVariable("CARBON_TEST_POSTGRES") is { Length: > 0 } value ? value : null;

    public DatabaseProvider Provider { get; private set; }

    /// <summary>The SQLite file, or the name of the PostgreSQL database.</summary>
    public string Database { get; private set; } = null!;

    public PersistenceStores Stores { get; private set; } = null!;

    public WorldDirectory World { get; private set; } = null!;

    public MailService Mail { get; private set; } = null!;

    public GameEconomy Economy { get; } = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    public MailSink Sink { get; } = new();

    public LogLines Log { get; } = new();

    public GuildVaultFixture.Clock Time { get; private set; } = null!;

    public GateMailStore Store { get; private set; } = null!;

    public uint Sword => this.Economy.Items.ResolveId("wood_sword");

    public uint Wood => this.Economy.Items.ResolveId("wood_log");

    private string ConnectionString => this.Provider == DatabaseProvider.Sqlite
        ? $"Data Source={this.Database}"
        : new NpgsqlConnectionStringBuilder(PostgresServer) { Database = this.Database, Pooling = false }.ConnectionString;

    /// <summary>Starts a server; <paramref name="previous"/> gives it the database and clock of a stopped one.</summary>
    public static async Task<MailFixture> CreateAsync(DatabaseProvider provider = DatabaseProvider.Sqlite, MailFixture? previous = null)
    {
        MailFixture f = new()
        {
            Provider = provider,
            Time = previous?.Time ?? new GuildVaultFixture.Clock(),
            _ownsDatabase = previous is null,
        };
        if (previous is not null)
        {
            f.Database = previous.Database;
        }
        else if (provider == DatabaseProvider.Sqlite)
        {
            f.Database = Path.Combine(Path.GetTempPath(), $"carbon-mail-{Guid.NewGuid():N}.db");
        }
        else
        {
            f.Database = $"carbon_mail_{Guid.NewGuid():N}";
            await AdminAsync($"CREATE DATABASE {f.Database};").ConfigureAwait(true);
        }

        f.Stores = PersistenceStoreFactory.Create(provider, f.ConnectionString);
        await f.Stores.Migrator.MigrateAsync().ConfigureAwait(true);
        f.World = new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => new AuthoritativeWorldDependencies
        {
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.WorldSeed,
            TileSize = template.TileSize,
            Frequency = template.Frequency,
            TickRate = 30,
            ChunkDeltaStore = f.Stores.ChunkDeltas,
            CharacterStore = f.Stores.Characters,
            OutboundSink = new AuthoritativeWorldMultiplayerTests.RecordingOutboundSink(),
            Economy = f.Economy,
            FoodCatalog = LoadFood(),
            Logger = f.Log,
        });
        await f.World.InitializeAllFromStoreAsync().ConfigureAwait(true);
        f.Store = new GateMailStore(f.Stores.Mail, () => f.World.DefaultWorld.IsLockHeldByCurrentThread);
        f.Mail = new MailService(
            f.Store, f.World, f.Sink, f.Stores.ChatModeration, ["darn"], () => f.Economy.Config.Mail,
            name => f._online.GetValueOrDefault(name), f.Log, f.Time);
        return f;
    }

    private static FoodCatalog LoadFood()
    {
        string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        NeedsConfig needs = new();
        return FoodCatalog.LoadFromJson(File.ReadAllText(Path.Combine(config, "food.json")), needs.FoodMax);
    }

    public async Task<CharacterRecord> CreateCharacterAsync(string name, long gold, int tilesAway = 0, params (int Slot, ItemSlot Item)[] bag)
    {
        Guid accountId = Guid.NewGuid();
        string login = "a" + accountId.ToString("N")[..20];
        (await this.Stores.Accounts.TryCreateAsync(new AccountRecord(accountId, login, login.ToUpperInvariant(), Nalix.Abstractions.Primitives.Bytes32.Zero, [1], DateTimeOffset.UnixEpoch, false))
            .ConfigureAwait(true)).Should().BeTrue();
        InventoryContainer container = new(PlayerInventoryLayout.TotalCapacity);
        foreach ((int slot, ItemSlot item) in bag)
        {
            container.SetSlot(slot, item);
        }

        float tile = this.World.DefaultWorld.TileSize;
        CharacterRecord record = new(
            Guid.NewGuid(), accountId, name, 100UL, default, (MailboxTileX + 0.5f + tilesAway) * tile, (MailboxTileY + 1.5f) * tile, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(container), DateTimeOffset.UtcNow, Gold: gold, WorldId: "skyhaven");
        (await this.Stores.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
        _records[name] = record;
        return record;
    }

    /// <summary>The row a character was created with.</summary>
    public CharacterRecord Created(string name) => _records[name];

    public void Enter(ulong connection, CharacterRecord record)
    {
        this.World.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);
        _online[record.Name] = connection;
        this.Step(4);
    }

    public async Task<CharacterRecord> JoinAsync(ulong connection, string name, long gold = 0L, params (int Slot, ItemSlot Item)[] bag)
    {
        CharacterRecord record = await this.CreateCharacterAsync(name, gold, bag: bag).ConfigureAwait(true);
        this.Enter(connection, record);
        return record;
    }

    public async Task<MailResultCode> SendAsync(ulong connection, string to, long gold = 0L, string text = "", params int[] slots)
    {
        Dictionary<int, ItemSlot> bag = this.Bag(connection);
        MailLine[] lines = [.. slots.Select(s => new MailLine(s, (ushort)bag[s].ItemId, bag[s].Quantity))];
        await this.PumpAsync(this.Mail.SendAsync(connection, to, text, gold, lines).AsTask()).ConfigureAwait(true);
        return this.Sink.Last(connection).Result;
    }

    public async Task<MailResultCode> RunAsync(ulong connection, MailRequestKind action, long mailId)
    {
        await this.PumpAsync(this.Mail.CommandAsync(connection, action, mailId).AsTask()).ConfigureAwait(true);
        return this.Sink.Last(connection).Result;
    }

    public async Task<MailInbox> InboxAsync(ulong connection, int page = 0)
    {
        await this.PumpAsync(this.Mail.QueryAsync(connection, open: true, page).AsTask()).ConfigureAwait(true);
        return this.Sink.Page(connection);
    }

    public async Task PumpAsync(Task task)
    {
        for (int i = 0; i < 4000 && !task.IsCompleted; i++)
        {
            this.Step(1);
            _ = await Task.WhenAny(task, Task.Delay(2)).ConfigureAwait(true);
        }

        task.IsCompleted.Should().BeTrue("the mail request must be answered");
        await task.ConfigureAwait(true);
    }

    public async Task UntilAsync(Task signal)
    {
        for (int i = 0; i < 4000 && !signal.IsCompleted; i++)
        {
            this.Step(1);
            _ = await Task.WhenAny(signal, Task.Delay(2)).ConfigureAwait(true);
        }

        signal.IsCompleted.Should().BeTrue();
    }

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.World.StepFixedTick();
        }
    }

    public Dictionary<int, ItemSlot> Bag(ulong connection)
    {
        List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
        this.World.TryGetInventorySnapshot(connection, slots).Should().BeTrue();
        return slots.Where(s => !s.Slot.IsEmpty).ToDictionary(s => (int)s.SlotIndex, s => s.Slot);
    }

    public long Gold(ulong connection)
    {
        this.World.DefaultWorld.TryGetWalletBalances(connection, out long gold, out _).Should().BeTrue();
        return gold;
    }

    /// <summary>Reads the saved row past every cache.</summary>
    public async Task<(Dictionary<int, ItemSlot> Bag, long Gold)> SavedAsync(Guid characterId)
    {
        using PersistenceStores fresh = PersistenceStoreFactory.Create(this.Provider, this.ConnectionString);
        CharacterRecord record = (await fresh.Characters.FindByIdAsync(characterId).ConfigureAwait(true))!;
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        InventoryBinaryCodec.TryDeserializeInto(record.InventoryBlob, bag).Should().BeTrue();
        Dictionary<int, ItemSlot> slots = [];
        for (int i = 0; i < bag.Capacity; i++)
        {
            if (!bag.GetSlot(i).IsEmpty)
            {
                slots[i] = bag.GetSlot(i);
            }
        }

        return (slots, record.Gold);
    }

    /// <summary>Makes the database refuse one kind of write to one table, until <see cref="RepairAsync"/>.</summary>
    public async Task BreakAsync(string table, string operation)
    {
        if (this.Provider == DatabaseProvider.Sqlite)
        {
            await this.SqlAsync($"CREATE TRIGGER broken BEFORE {operation} ON {table} BEGIN SELECT RAISE(ABORT, 'broken'); END;")
                .ConfigureAwait(true);
            return;
        }

        await this.SqlAsync(
            "CREATE OR REPLACE FUNCTION broken() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'broken'; END $$; " +
            $"CREATE TRIGGER broken BEFORE {operation} ON {table} FOR EACH ROW EXECUTE FUNCTION broken();").ConfigureAwait(true);
    }

    public Task RepairAsync(string table) => this.SqlAsync(
        this.Provider == DatabaseProvider.Sqlite ? "DROP TRIGGER broken;" : $"DROP TRIGGER broken ON {table};");

    public async Task<long> ScalarAsync(string sql)
    {
        using System.Data.Common.DbConnection connection = await this.OpenAsync().ConfigureAwait(true);
        using System.Data.Common.DbCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(await command.ExecuteScalarAsync().ConfigureAwait(true), CultureInfo.InvariantCulture);
    }

    public async Task SqlAsync(string sql)
    {
        using System.Data.Common.DbConnection connection = await this.OpenAsync().ConfigureAwait(true);
        using System.Data.Common.DbCommand command = connection.CreateCommand();
        command.CommandText = sql;
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(true);
    }

    public void Dispose()
    {
        this.Stores.Dispose();
        if (!_ownsDatabase)
        {
            return;
        }

        if (this.Provider == DatabaseProvider.Sqlite)
        {
            SqliteConnection.ClearAllPools();
            foreach (string file in new[] { this.Database, this.Database + "-wal", this.Database + "-shm" })
            {
                File.Delete(file);
            }

            return;
        }

        AdminAsync($"DROP DATABASE IF EXISTS {this.Database} WITH (FORCE);").GetAwaiter().GetResult();
    }

    private static async Task AdminAsync(string sql)
    {
        using NpgsqlConnection connection = new(PostgresServer);
        await connection.OpenAsync().ConfigureAwait(false);
        using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = sql;
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    private async Task<System.Data.Common.DbConnection> OpenAsync()
    {
        System.Data.Common.DbConnection connection = this.Provider == DatabaseProvider.Sqlite
            ? new SqliteConnection(this.ConnectionString)
            : new NpgsqlConnection(this.ConnectionString);
        await connection.OpenAsync().ConfigureAwait(true);
        return connection;
    }

    internal sealed class MailSink : IMailOutboundSink
    {
        private readonly Lock _gate = new();
        private readonly List<(ulong Connection, MailRequestKind Request, MailResultCode Result, long Id, int Unread)> _notices = [];
        private readonly List<(ulong Connection, MailInbox Inbox)> _pages = [];

        public (ulong Connection, MailRequestKind Request, MailResultCode Result, long Id, int Unread) Last(ulong connectionId)
        {
            lock (_gate)
            {
                return _notices.Last(n => n.Connection == connectionId);
            }
        }

        public MailInbox Page(ulong connectionId)
        {
            lock (_gate)
            {
                return _pages.Last(p => p.Connection == connectionId).Inbox;
            }
        }

        public void SendMailPage(ulong connectionId, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs)
        {
            lock (_gate)
            {
                _pages.Add((connectionId, inbox));
            }
        }

        public void SendMailNotice(ulong connectionId, MailRequestKind request, MailResultCode result, long mailId, int unread)
        {
            lock (_gate)
            {
                _notices.Add((connectionId, request, result, mailId, unread));
            }
        }
    }

    /// <summary>Every line logged by the world and the mail service.</summary>
    internal sealed class LogLines : ILogger
    {
        private readonly Lock _gate = new();
        private readonly List<string> _lines = [];

        public string All
        {
            get
            {
                lock (_gate)
                {
                    return string.Join('\n', _lines);
                }
            }
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (_gate)
            {
                _lines.Add(formatter(state, exception) + exception);
            }
        }
    }

    /// <summary>The mail store, able to hold a commit back or lose its answer; no call may hold the world lock.</summary>
    internal sealed class GateMailStore(IMailStore inner, Func<bool> isWorldLocked) : IMailStore
    {
        private TaskCompletionSource? _release;
        private TaskCompletionSource? _entered;

        public bool LoseTheAnswer { get; set; }

        public int CallsUnderTheWorldLock { get; private set; }

        public (Task Entered, TaskCompletionSource Release) HoldNextCommit()
        {
            _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return (_entered.Task, _release);
        }

        public Task ExpireAsync(long nowUnixMs, long keepMs, CancellationToken ct = default) => this.Seen().ExpireAsync(nowUnixMs, keepMs, ct);

        public Task<MailRecipient?> FindRecipientAsync(string name, CancellationToken ct = default) => this.Seen().FindRecipientAsync(name, ct);

        public Task<MailInbox> ListAsync(Guid characterId, int page, int pageSize, long nowUnixMs, CancellationToken ct = default) =>
            this.Seen().ListAsync(characterId, page, pageSize, nowUnixMs, ct);

        public Task<int> CountUnreadAsync(Guid characterId, long nowUnixMs, CancellationToken ct = default) =>
            this.Seen().CountUnreadAsync(characterId, nowUnixMs, ct);

        public Task<MailRecord?> FindAsync(Guid characterId, long mailId, long nowUnixMs, CancellationToken ct = default) =>
            this.Seen().FindAsync(characterId, mailId, nowUnixMs, ct);

        public Task<bool> MarkReadAsync(Guid characterId, long mailId, CancellationToken ct = default) =>
            this.Seen().MarkReadAsync(characterId, mailId, ct);

        public Task<MailResultCode> DeleteAsync(Guid characterId, long mailId, CancellationToken ct = default) =>
            this.Seen().DeleteAsync(characterId, mailId, ct);

        public Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default) => this.Seen().IsCommittedAsync(operationId, ct);

        public async Task<MailResultCode> CommitAsync(MailCommit commit, CancellationToken ct = default)
        {
            IMailStore store = this.Seen();
            if (_release is { } release)
            {
                _release = null;
                _entered!.SetResult();
                await release.Task.ConfigureAwait(false);
            }

            MailResultCode result = await store.CommitAsync(commit, ct).ConfigureAwait(false);
            return this.LoseTheAnswer ? throw new IOException("The connection dropped after the commit.") : result;
        }

        private IMailStore Seen()
        {
            if (isWorldLocked())
            {
                this.CallsUnderTheWorldLock++;
            }

            return inner;
        }
    }
}
