// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Auction;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Economy;
using Carbon.Economy.Auction;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Primitives;

namespace Carbon.Host.Tests;

/// <summary>A server on a real SQLite database with the auction house (ADR-086). Each character has its own account.</summary>
internal sealed class AuctionFixture : IDisposable
{
    private readonly bool _ownsDatabase;

    private AuctionFixture(string path, bool ownsDatabase)
    {
        this.DatabasePath = path;
        _ownsDatabase = ownsDatabase;
    }

    public string DatabasePath { get; }

    public PersistenceStores Stores { get; private set; } = null!;

    public WorldDirectory World { get; private set; } = null!;

    public AuctionService Auction { get; private set; } = null!;

    public GameEconomy Economy { get; } = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    /// <summary>What the worlds sent; the trade tests read the trade window's revision from it.</summary>
    public AuthoritativeWorldMultiplayerTests.RecordingOutboundSink Outbound { get; } = new();

    public AuctionSink Sink { get; } = new();

    public GuildVaultFixture.Clock Time { get; private set; } = null!;

    public GuildVaultFixture.GateCharacterStore Characters { get; private set; } = null!;

    public GateAuctionStore Store { get; private set; } = null!;

    public uint Sword => this.Economy.Items.ResolveId("wood_sword");

    public uint Log => this.Economy.Items.ResolveId("wood_log");

    public static async Task<AuctionFixture> CreateAsync(string? path = null, GuildVaultFixture.Clock? time = null)
    {
        AuctionFixture f = new(path ?? Path.Combine(Path.GetTempPath(), $"carbon-auction-{Guid.NewGuid():N}.db"), path is null)
        {
            Time = time ?? new GuildVaultFixture.Clock(),
        };
        f.Stores = PersistenceStoreFactory.Create(DatabaseProvider.Sqlite, $"Data Source={f.DatabasePath}");
        await f.Stores.Migrator.MigrateAsync().ConfigureAwait(true);
        f.Characters = new GuildVaultFixture.GateCharacterStore(f.Stores.Characters);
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
            CharacterStore = f.Characters,
            OutboundSink = f.Outbound,
            Economy = f.Economy,
            FoodCatalog = LoadFood(),
            Logger = NullLogger.Instance,
        });
        await f.World.InitializeAllFromStoreAsync().ConfigureAwait(true);
        f.Store = new GateAuctionStore(f.Stores.Auction, () => f.World.DefaultWorld.IsLockHeldByCurrentThread);
        f.Auction = new AuctionService(f.Store, f.World, f.Sink, () => f.Economy.Config.Auction, NullLogger.Instance, f.Time);
        return f;
    }

    private static FoodCatalog LoadFood()
    {
        string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        NeedsConfig needs = new();
        return FoodCatalog.LoadFromJson(File.ReadAllText(Path.Combine(config, "food.json")), needs.FoodMax);
    }

    public async Task<CharacterRecord> CreateCharacterAsync(
        string name, long gold, Guid? account = null, int tilesAway = 0, params (int Slot, ItemSlot Item)[] bag)
    {
        Guid accountId = account ?? Guid.NewGuid();
        if (await this.Stores.Accounts.FindByIdAsync(accountId).ConfigureAwait(true) is null)
        {
            string login = "a" + accountId.ToString("N")[..20];
            (await this.Stores.Accounts.TryCreateAsync(new AccountRecord(accountId, login, login.ToUpperInvariant(), Bytes32.Zero, [1], DateTimeOffset.UnixEpoch, false))
                .ConfigureAwait(true)).Should().BeTrue();
        }

        InventoryContainer container = new(PlayerInventoryLayout.TotalCapacity);
        foreach ((int slot, ItemSlot item) in bag)
        {
            container.SetSlot(slot, item);
        }

        float tile = this.World.DefaultWorld.TileSize;
        CharacterRecord record = new(
            Guid.NewGuid(), accountId, name, 100UL, default, (AuctionSite.TileX + 0.5f + tilesAway) * tile, (AuctionSite.TileY + 1.5f) * tile, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(container), DateTimeOffset.UtcNow, Gold: gold, WorldId: "skyhaven");
        (await this.Stores.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
        return record;
    }

    public void Enter(ulong connection, CharacterRecord record)
    {
        this.World.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);
        this.Step(4);
    }

    public async Task<CharacterRecord> JoinAsync(ulong connection, string name, long gold = 0L, params (int Slot, ItemSlot Item)[] bag)
    {
        CharacterRecord record = await this.CreateCharacterAsync(name, gold, bag: bag).ConfigureAwait(true);
        this.Enter(connection, record);
        return record;
    }

    public Task Create(ulong connection, int bagSlot, long price)
    {
        ItemSlot item = this.Bag(connection).GetValueOrDefault(bagSlot);
        return this.Auction.CreateAsync(connection, bagSlot, (ushort)item.ItemId, item.Quantity, price).AsTask();
    }

    public Task Command(ulong connection, AuctionRequestKind action, long id, long price = 0L) =>
        this.Auction.CommandAsync(connection, action, id, price).AsTask();

    public async Task<AuctionResultCode> ListAsync(ulong connection, int bagSlot, long price)
    {
        await this.PumpAsync(this.Create(connection, bagSlot, price)).ConfigureAwait(true);
        return this.Sink.Last(connection).Result;
    }

    public async Task<AuctionResultCode> RunAsync(ulong connection, AuctionRequestKind action, long id, long price = 0L)
    {
        await this.PumpAsync(this.Command(connection, action, id, price)).ConfigureAwait(true);
        return this.Sink.Last(connection).Result;
    }

    public async Task<AuctionSearchResult> SearchAsync(ulong connection, AuctionFilter? filter = null)
    {
        await this.PumpAsync(this.Auction.QueryAsync(connection, filter ?? Everything()).AsTask()).ConfigureAwait(true);
        return this.Sink.Page(connection);
    }

    public static AuctionFilter Everything(AuctionSort sort = AuctionSort.EndingSoon) =>
        new(0, AuctionLimits.Any, AuctionLimits.Any, sort, []);

    public async Task PumpAsync(Task task)
    {
        for (int i = 0; i < 4000 && !task.IsCompleted; i++)
        {
            this.Step(1);
            _ = await Task.WhenAny(task, Task.Delay(2)).ConfigureAwait(true);
        }

        task.IsCompleted.Should().BeTrue("the auction request must be answered");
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
        using PersistenceStores fresh = PersistenceStoreFactory.Create(DatabaseProvider.Sqlite, $"Data Source={this.DatabasePath}");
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

    public async Task<long> ScalarAsync(string sql)
    {
        using SqliteConnection connection = new($"Data Source={this.DatabasePath}");
        await connection.OpenAsync().ConfigureAwait(true);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(await command.ExecuteScalarAsync().ConfigureAwait(true), System.Globalization.CultureInfo.InvariantCulture);
    }

    public async Task ExecuteSqlAsync(string sql)
    {
        using SqliteConnection connection = new($"Data Source={this.DatabasePath}");
        await connection.OpenAsync().ConfigureAwait(true);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(true);
    }

    public void Dispose()
    {
        this.Stores.Dispose();
        if (_ownsDatabase)
        {
            SqliteConnection.ClearAllPools();
            foreach (string file in new[] { this.DatabasePath, this.DatabasePath + "-wal", this.DatabasePath + "-shm" })
            {
                File.Delete(file);
            }
        }
    }

    internal sealed class AuctionSink : IAuctionOutboundSink
    {
        private readonly Lock _gate = new();
        private readonly List<(ulong Connection, AuctionRequestKind Request, AuctionResultCode Result, long Id)> _results = [];
        private readonly List<(ulong Connection, AuctionSearchResult Page)> _pages = [];
        private readonly List<(ulong Connection, AuctionOwnView View)> _own = [];

        public (ulong Connection, AuctionRequestKind Request, AuctionResultCode Result, long Id) Last(ulong connectionId)
        {
            lock (_gate)
            {
                return _results.Last(r => r.Connection == connectionId);
            }
        }

        public AuctionSearchResult Page(ulong connectionId)
        {
            lock (_gate)
            {
                return _pages.Last(r => r.Connection == connectionId).Page;
            }
        }

        public AuctionOwnView Own(ulong connectionId)
        {
            lock (_gate)
            {
                return _own.Last(r => r.Connection == connectionId).View;
            }
        }

        public void SendAuctionPage(ulong connectionId, int page, AuctionSearchResult result, Guid viewerAccount, long nowUnixMs)
        {
            lock (_gate)
            {
                _pages.Add((connectionId, result));
            }
        }

        public void SendAuctionOwnStatus(ulong connectionId, AuctionOwnView view)
        {
            lock (_gate)
            {
                _own.Add((connectionId, view));
            }
        }

        public void SendAuctionResult(ulong connectionId, AuctionRequestKind request, AuctionResultCode result, long id)
        {
            lock (_gate)
            {
                _results.Add((connectionId, request, result, id));
            }
        }
    }

    /// <summary>The auction store, able to hold a commit back or lose its answer; no call may hold the world lock.</summary>
    internal sealed class GateAuctionStore(IAuctionStore inner, Func<bool> isWorldLocked) : IAuctionStore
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

        public Task ExpireAsync(long nowUnixMs, CancellationToken ct = default) => this.Seen(inner).ExpireAsync(nowUnixMs, ct);

        public Task<AuctionSearchResult> SearchAsync(AuctionFilter filter, long nowUnixMs, CancellationToken ct = default) =>
            this.Seen(inner).SearchAsync(filter, nowUnixMs, ct);

        public Task<AuctionListingRecord?> FindAsync(long listingId, CancellationToken ct = default) => this.Seen(inner).FindAsync(listingId, ct);

        public Task<AuctionClaimRecord?> FindClaimAsync(Guid characterId, long listingId, CancellationToken ct = default) =>
            this.Seen(inner).FindClaimAsync(characterId, listingId, ct);

        public Task<IReadOnlyList<AuctionListingRecord>> ListBySellerAsync(Guid characterId, CancellationToken ct = default) =>
            this.Seen(inner).ListBySellerAsync(characterId, ct);

        public Task<IReadOnlyList<AuctionClaimRecord>> ListClaimsAsync(Guid characterId, int limit, CancellationToken ct = default) =>
            this.Seen(inner).ListClaimsAsync(characterId, limit, ct);

        public Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default) => this.Seen(inner).IsCommittedAsync(operationId, ct);

        public async Task<AuctionResultCode> CommitAsync(AuctionCommit commit, CancellationToken ct = default)
        {
            IAuctionStore store = this.Seen(inner);
            if (_release is { } release)
            {
                _release = null;
                _entered!.SetResult();
                await release.Task.ConfigureAwait(false);
            }

            AuctionResultCode result = await store.CommitAsync(commit, ct).ConfigureAwait(false);
            return this.LoseTheAnswer ? throw new IOException("The connection dropped after the commit.") : result;
        }

        private IAuctionStore Seen(IAuctionStore store)
        {
            if (isWorldLocked())
            {
                this.CallsUnderTheWorldLock++;
            }

            return store;
        }
    }
}
