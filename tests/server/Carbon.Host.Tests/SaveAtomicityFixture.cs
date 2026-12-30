// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Auction;
using Carbon.Application.Chat;
using Carbon.Application.Mail;
using Carbon.Application.World;
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.PlayerTrade;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Economy.Bounties;
using Carbon.Host.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>
/// The shipped worlds on a SQLite database whose stores die after a set number of writes. A second server on the same
/// database then shows what a crash at that point would have left.
/// </summary>
internal sealed class SaveAtomicityFixture : IDisposable
{
    public const string Town = "skyhaven";

    private readonly TestDatabase _database;
    private readonly CarbonDatabase _stores;
    private readonly Dictionary<ulong, (Guid Id, ulong NetworkId)> _players = [];

    private readonly bool _bounties;
    private SharedBounties? _shared;
    private int _nextId;

    private SaveAtomicityFixture(TestDatabase database, CarbonDatabase stores, bool bounties)
    {
        _bounties = bounties;
        _database = database;
        _stores = stores;
        this.Power = new PowerSwitch();
        _stores.BeforeWriteHook = (_, _) => this.Power.Write();
        _stores.AsyncWriteGate = async (table, _, ct) =>
        {
            if (table == "bounty_boards")
            {
                await this.Power.PassBoardGateAsync().ConfigureAwait(false);
            }
            else
            {
                await this.Power.PassGateAsync().ConfigureAwait(false);
            }
        };
        this.World = this.NewCrashingWorld();
    }

    public GameEconomy Economy { get; } = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    public PowerSwitch Power { get; }

    public CarbonDatabase Stores => _stores;

    public RecordingOutboundSink Outbound { get; } = new();

    public AuctionFixture.AuctionSink AuctionSink { get; } = new();

    public WorldDirectory World { get; private set; }

    public AuthoritativeWorld TownWorld => this.WorldNamed(Town);

    public uint Log => this.Economy.Items.ResolveId("wood_log");

    public uint Sword => this.Economy.Items.ResolveId("wood_sword");

    public int ChestX => (int)MathF.Floor(this.TownWorld.DefaultSpawnWorldPosition.X / this.TownWorld.TileSize) + 1;

    public int ChestY => (int)MathF.Floor(this.TownWorld.DefaultSpawnWorldPosition.Y / this.TownWorld.TileSize);

    /// <summary>With <paramref name="bounties"/> every world has the bounty board of the database.</summary>
    public static async Task<SaveAtomicityFixture> CreateAsync(bool bounties = false)
    {
        TestDatabase database = TestDatabase.Create();
        SaveAtomicityFixture fixture = new(database, database.Open(), bounties);
        await fixture.World.InitializeAllFromStoreAsync().ConfigureAwait(true);
        return fixture;
    }

    public AuthoritativeWorld WorldNamed(string id)
    {
        this.World.TryGetWorld(id, out AuthoritativeWorld? world).Should().BeTrue();
        return world!;
    }

    /// <summary>A second server on the same database, with the power back: nobody is in it yet.</summary>
    public async Task RestartAsync()
    {
        this.Power.WritesLeft = int.MaxValue;
        this.Power.FailsOnce = false;
        _players.Clear();
        this.World = this.NewCrashingWorld();
        await this.World.InitializeAllFromStoreAsync().ConfigureAwait(true);
    }

    /// <summary>The saved row of a character.</summary>
    public async Task<CharacterRecord> SavedRecordAsync(Guid characterId) =>
        (await _database.Characters.FindByIdAsync(characterId).ConfigureAwait(true))!;

    /// <summary>How many guard posts the saved chunks say a war horn went into and has not come back from.</summary>
    public async Task<int> SavedHornsInMarksAsync()
    {
        int horns = 0;
        foreach (ChunkDeltaRecord record in await _database.Database.ChunkDeltas.LoadAllAsync().ConfigureAwait(true))
        {
            horns += ChunkDelta.Deserialize(record.Payload, 0UL, StructureCatalog.LoadEmbedded()).Battle.DefenceMarks.Values.Count(m => m.IsActive || m.IsHornOwed);
        }

        return horns;
    }

    /// <summary>Whether the saved chunks hold the prop on the tile as destroyed.</summary>
    public async Task<bool> SavedPropGoneAsync(int tileX, int tileY)
    {
        int key = ChunkDelta.ToLocalIndex(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY));
        return (await _database.Database.ChunkDeltas.LoadAllAsync().ConfigureAwait(true))
            .Where(r => r.WorldId == "overworld" && r.ChunkX == Chunk2D.ToChunkCoord(tileX) && r.ChunkY == Chunk2D.ToChunkCoord(tileY))
            .Any(r => ChunkDelta.Deserialize(r.Payload, 0UL, StructureCatalog.LoadEmbedded()).Props.PropStates.TryGetValue(key, out PropDestructibility state) && state.IsDestroyed);
    }

    public AuctionService NewAuction() =>
        new(
            _stores.Auction,
            this.World.AuctionSteps,
            this.AuctionSink,
            () => this.Economy.Config.Auction,
            NullLogger.Instance,
            new ManualClock());

    public async Task<CharacterRecord> CreateCharacterAsync(string name, params (int Slot, uint Item, int Quantity)[] items)
    {
        int n = Interlocked.Increment(ref _nextId);
        Guid accountId = new(n, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1);
        Guid characterId = new(n, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2);
        string login = "a" + accountId.ToString("N")[..20];
        (await _stores.Accounts.TryCreateAsync(new AccountRecord(accountId, login, login.ToUpperInvariant(), new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false))
            .ConfigureAwait(true)).Should().BeTrue();
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        foreach ((int slot, uint item, int quantity) in items)
        {
            bag.SetSlot(slot, new ItemSlot(item, quantity));
        }

        Vector2 at = this.TownWorld.DefaultSpawnWorldPosition;
        CharacterRecord record = new(
            characterId, accountId, name, 100UL, default, at.X, at.Y, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(bag), ManualClock.DefaultStart, Gold: 1000L, WorldId: Town);
        (await _stores.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
        return record;
    }

    public async Task<CharacterRecord> JoinAsync(ulong connection, string name, params (int Slot, uint Item, int Quantity)[] items)
    {
        CharacterRecord record = await this.CreateCharacterAsync(name, items).ConfigureAwait(true);
        this.Enter(connection, record);
        return record;
    }

    public void Enter(ulong connection, CharacterRecord record)
    {
        EnterWorldOutcome outcome = this.World.TryEnterWorld(connection, record);
        outcome.Status.Should().Be(OpStatus.Ok);
        _players[connection] = (record.Id, outcome.PlayerNetworkId);
        this.Step(4);
    }

    /// <summary>An empty chest one tile east of the town spawn, a village's unless <paramref name="owner"/> says otherwise.</summary>
    public void PlaceChest(ulong owner = StructureOwners.Village)
    {
        AuthoritativeWorld town = this.TownWorld;
        town.Chunks.Buildings.ForcePlaceStructure(this.ChestX, this.ChestY, StructureKind.WoodChest);
        ChunkDelta delta = this.ChestDelta(town);
        delta.Buildings.SetStructureRecord(
            Chunk2D.ToLocalCoord(this.ChestX),
            Chunk2D.ToLocalCoord(this.ChestY),
            new StructureRecord(owner, 0, 0, StructureRotation.North, StructureKind.WoodFloor));
        town.Chunks.ImportDelta(delta);
    }

    public async Task MoveChestAsync(ulong connection, bool take, ushort bagSlot, ushort quantity)
    {
        Task<WorldMutationOutcome> move = this.World.StorageOf(connection)
            .SubmitChestTransferAsync(connection, this.ChestX, this.ChestY, 0, take, bagSlot, quantity, (ushort)this.Log)
            .AsTask();
        await this.PumpAsync(move).ConfigureAwait(true);
        (await move.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
    }

    public async Task TradeAsync(ulong from, ulong to, ushort bagSlot, int quantity)
    {
        await this.TradeStepAsync(this.World.PlayerTradeOf(from).SubmitTradeRequestAsync(from, _players[to].NetworkId)).ConfigureAwait(true);
        await this.TradeStepAsync(this.World.PlayerTradeOf(to).SubmitTradeRespondAsync(to, _players[from].NetworkId, accept: true)).ConfigureAwait(true);
        uint id = this.LastTrade(to).SessionId;
        await this.TradeStepAsync(this.World.PlayerTradeOf(from).SubmitTradeOfferAsync(from, id, 0L, [bagSlot], [(ushort)this.Log], [(ushort)quantity])).ConfigureAwait(true);
        await this.TradeCommandAsync(from, id, PlayerTradeAction.Lock).ConfigureAwait(true);
        await this.TradeCommandAsync(to, id, PlayerTradeAction.Lock).ConfigureAwait(true);
        this.Step(3 * 30);
        await this.TradeCommandAsync(from, id, PlayerTradeAction.Confirm).ConfigureAwait(true);
        await this.TradeCommandAsync(to, id, PlayerTradeAction.Confirm).ConfigureAwait(true);
        this.LastTrade(to).Result.Should().Be(PlayerTradeResult.Completed);
    }

    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.World.StepFixedTick();
        }
    }

    public async Task PumpAsync(Task task)
    {
        await Eventually.UntilAsync(() => task.IsCompleted, "the command must be answered", () => this.Step(1), pauseMilliseconds: 2).ConfigureAwait(true);
        await task.ConfigureAwait(true);
    }

    /// <summary>A save that is allowed to fail: the power may be gone.</summary>
    public async Task TryFlushAsync()
    {
        try
        {
            await this.World.FlushDirtyPersistenceAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or AggregateException)
        {
        }
    }

    public Dictionary<int, ItemSlot> Bag(ulong connection)
    {
        List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
        this.World.TryGetInventorySnapshot(connection, slots).Should().BeTrue();
        return slots.Where(s => !s.Slot.IsEmpty).ToDictionary(s => (int)s.SlotIndex, s => s.Slot);
    }

    public int Count(ulong connection, uint item) => this.Bag(connection).Values.Where(s => s.ItemId == item).Sum(s => s.Quantity);

    /// <summary>How many of <paramref name="item"/> the saved row of a character holds.</summary>
    public async Task<int> SavedCountAsync(Guid characterId, uint item)
    {
        CharacterRecord record = (await _database.Characters.FindByIdAsync(characterId).ConfigureAwait(true))!;
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        InventoryBinaryCodec.TryDeserializeInto(record.InventoryBlob, bag).Should().BeTrue();
        return bag.Slots.ToArray().Where(s => s.ItemId == item).Sum(s => s.Quantity);
    }

    /// <summary>How many logs the saved chest holds, read by a server started on the database.</summary>
    public async Task<int> SavedChestLogsAsync()
    {
        CarbonDatabase fresh = _database.Database;
        WorldDirectory reloaded = this.NewWorld(fresh, fresh.Characters, fresh.ChunkDeltas, fresh.WorldRows);
        await reloaded.InitializeAllFromStoreAsync().ConfigureAwait(true);
        reloaded.TryGetWorld(Town, out AuthoritativeWorld? town).Should().BeTrue();
        return this.ChestDelta(town!).Contents.TryGetChest(Chunk2D.ToLocalCoord(this.ChestX), Chunk2D.ToLocalCoord(this.ChestY), out ChestState? chest)
            ? chest!.GetSlot(0).Quantity
            : 0;
    }

    /// <summary>The contract the saved board of a character holds, or null.</summary>
    public async Task<BountyHeldContract?> SavedContractAsync(Guid characterId) =>
        (await _database.Bounties.LoadBoardAsync(characterId).ConfigureAwait(true))?.Held;

    /// <summary>The gold the contract in a slot of a hero's board would pay, before any cap.</summary>
    public int RewardGold(PlayerState hero, WorldBountyOutcome board, int slot) =>
        _shared!.Service.GetCharacterContracts(hero.SourceCharacter.Id, board.DayNumber, board.DailyTurnsUsed)[slot].RewardGold;

    public void Dispose() => _database.Dispose();

    private ChunkDelta ChestDelta(AuthoritativeWorld town)
    {
        _ = town.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(this.ChestX), Chunk2D.ToChunkCoord(this.ChestY));
        town.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(this.ChestX), Chunk2D.ToChunkCoord(this.ChestY), out ChunkDelta? delta).Should().BeTrue();
        return delta!;
    }

    private WorldDirectory NewCrashingWorld() =>
        this.NewWorld(_stores, _stores.Characters, _stores.ChunkDeltas, _stores.WorldRows);

    /// <summary>A letter from a player, sent from the mailbox placed beside them.</summary>
    public async Task<MailResultCode> SendLetterAsync(ulong connection, string to)
    {
        MailFixture.MailSink sink = new();
        MailFixture.LogLines log = new();
        ManualClock time = new();
        ChatParts chat = new(new ChatRules(), new SocialDesk.Recorder(), _stores.ChatModeration, time);
        MailService mail = new(
            _stores.Mail, this.World.MailSteps, new MailPost(sink, _ => 0UL),
            new MailChatRules(chat.Moderation, []), () => this.Economy.Config.Mail, log, time);
        this.TownWorld.Chunks.Buildings.ForcePlaceStructure(this.ChestX - 1, this.ChestY - 1, StructureKind.Mailbox);
        await this.PumpAsync(mail.SendAsync(connection, to, "hello", 0L, []).AsTask()).ConfigureAwait(true);
        return sink.Last(connection).Result;
    }

    private WorldDirectory NewWorld(
        CarbonDatabase stores,
        CharacterStore characters,
        Carbon.Application.Data.Stores.World.ChunkDeltaStore chunks,
        WorldRowsStore rows)
    {
        GameplayEntropy entropy = TestGameplayEntropy.Create(1UL);
        _shared = _bounties
            ? new SharedBounties(
                _stores.Bounties, entropy, TestWorld.Dependencies(this.Outbound).Creatures,
                this.Economy.Items)
            : null;
        SharedWorldState? shared = _shared is null ? null : new SharedWorldState(TestWorld.EphemeralDatabase.Tower, _shared);
        return new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template =>
        {
            AuthoritativeWorldDependencies dependencies = TestWorld.Dependencies(template, this.Outbound) with
            {
                ChunkDeltaStore = chunks,
                CharacterStore = characters,
                FarmPlots = stores.FarmPlots,
                WorldRows = rows,
                Economy = this.Economy,
            };
            return shared is null ? dependencies : dependencies with { Entropy = entropy, Shared = shared };
        });
    }

    private PlayerTradeStatusSnapshot LastTrade(ulong connection) =>
        this.Outbound.PlayerTradeStatuses.Last(s => s.ConnectionId == connection).Status;

    private Task TradeCommandAsync(ulong connection, uint id, PlayerTradeAction action)
    {
        this.TownWorld.TradeTable.TryGet(connection, out ActivePlayerTrade? session).Should().BeTrue();
        return this.TradeStepAsync(this.World.PlayerTradeOf(connection).SubmitTradeCommandAsync(connection, id, action, session!.Agreement.Revision));
    }

    private async Task TradeStepAsync(ValueTask<WorldMutationOutcome> pending)
    {
        Task<WorldMutationOutcome> task = pending.AsTask();
        await this.PumpAsync(task).ConfigureAwait(true);
    }

    /// <summary>The server's power: it lets <see cref="WritesLeft"/> more writes through.</summary>
    internal sealed class PowerSwitch
    {
        public int WritesLeft { get; set; } = int.MaxValue;

        /// <summary>Set to make the next save of a character or commit wait: <see cref="Waiting"/> completes once it does.</summary>
        public TaskCompletionSource? Gate { get; set; }

        public TaskCompletionSource Waiting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task PassGateAsync()
        {
            if (this.Gate is { } gate)
            {
                this.Gate = null;
                this.Waiting.SetResult();
                await gate.Task.ConfigureAwait(false);
            }
        }

        /// <summary>Set to make the next write of boards alone wait: <see cref="BoardsWaiting"/> completes once it does.</summary>
        public TaskCompletionSource? BoardGate { get; set; }

        public TaskCompletionSource BoardsWaiting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task PassBoardGateAsync()
        {
            if (this.BoardGate is { } gate)
            {
                this.BoardGate = null;
                this.BoardsWaiting.SetResult();
                await gate.Task.ConfigureAwait(false);
            }
        }

        /// <summary>Set to make the store fail once and work again, instead of staying gone.</summary>
        public bool FailsOnce { get; set; }

        public void Write()
        {
            if (this.WritesLeft <= 0)
            {
                if (this.FailsOnce)
                {
                    this.WritesLeft = int.MaxValue;
                }

                throw new IOException("The server is gone.");
            }

            this.WritesLeft--;
        }
    }
}
