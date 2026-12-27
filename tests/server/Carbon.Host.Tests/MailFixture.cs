// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.Chat;
using Carbon.Application.Mail;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Mail;
using Carbon.Economy;
using Carbon.Host.Tests.Fakes;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;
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
    private TestDatabase _database = null!;

    private MailFixture()
    {
    }

    public static TheoryData<DatabaseProvider> Providers => TestDatabase.Providers;

    public DatabaseProvider Provider => _database.Provider;

    public PersistenceStores Stores { get; private set; } = null!;

    public WorldDirectory World { get; private set; } = null!;

    public MailService Mail { get; private set; } = null!;

    public GameEconomy Economy { get; } = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    public MailSink Sink { get; } = new();

    public LogLines Log { get; } = new();

    public ManualClock Time { get; private set; } = null!;

    public GateMailStore Store { get; private set; } = null!;

    public HeldModerationStore Moderation { get; private set; } = null!;

    /// <summary>The chat over the same moderation rows as the mail.</summary>
    public ChatParts Chat { get; private set; } = null!;

    public uint Sword => this.Economy.Items.ResolveId("wood_sword");

    public uint Wood => this.Economy.Items.ResolveId("wood_log");

    /// <summary>Starts a server; <paramref name="previous"/> gives it the database and clock of a stopped one.</summary>
    public static async Task<MailFixture> CreateAsync(DatabaseProvider provider = DatabaseProvider.Sqlite, MailFixture? previous = null)
    {
        MailFixture f = new()
        {
            Time = previous?.Time ?? new ManualClock(GuildVaultFixture.ClockStart),
            _ownsDatabase = previous is null,
            _database = previous?._database ?? TestDatabase.Create(provider),
        };

        f.Stores = await f._database.OpenWithSchemaAsync().ConfigureAwait(true);
        f.World = new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new RecordingOutboundSink()) with
        {
            ChunkDeltaStore = f.Stores.ChunkDeltas,
            CharacterStore = f.Stores.Characters,
            WorldRows = new InMemoryWorldRowsStore(characters: f.Stores.Characters, chunks: f.Stores.ChunkDeltas),
            Economy = f.Economy,
            FoodCatalog = LoadFood(),
            Logger = f.Log,
            Time = f.Time,
        });
        await f.World.InitializeAllFromStoreAsync().ConfigureAwait(true);
        f.Store = new GateMailStore(f.Stores.Mail, () => f.World.DefaultWorld.IsLockHeldByCurrentThread);
        f.Moderation = new HeldModerationStore(f.Stores.ChatModeration);
        f.Chat = new ChatParts(new ChatRules(), new SocialDesk.Recorder(), f.Moderation, f.Time);
        f.Mail = new MailService(
            f.Store, f.World.MailSteps, new MailPost(f.Sink, name => f._online.GetValueOrDefault(name)),
            new MailChatRules(f.Chat.Moderation, ["darn"]), () => f.Economy.Config.Mail, f.Log, f.Time);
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
        (await this.Stores.Accounts.TryCreateAsync(new AccountRecord(accountId, login, login.ToUpperInvariant(), new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false))
            .ConfigureAwait(true)).Should().BeTrue();
        InventoryContainer container = new(PlayerInventoryLayout.TotalCapacity);
        foreach ((int slot, ItemSlot item) in bag)
        {
            container.SetSlot(slot, item);
        }

        float tile = this.World.DefaultWorld.TileSize;
        CharacterRecord record = new(
            Guid.NewGuid(), accountId, name, 100UL, default, (MailboxTileX + 0.5f + tilesAway) * tile, (MailboxTileY + 1.5f) * tile, 100f, 100f, 0,
            InventoryBinaryCodec.Serialize(container), ManualClock.DefaultStart, Gold: gold, WorldId: "skyhaven");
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

    /// <summary>A letter from the game to a character.</summary>
    public Task DeliverAsync(Guid characterId, string characterName, params ItemSlot[] items) =>
        this.PumpAsync(this.Mail.Letters.DeliverAsync(characterId, characterName, items));

    public async Task PumpAsync(Task task)
    {
        await Eventually.UntilAsync(() => task.IsCompleted, "the mail request must be answered", () => this.Step(1), pauseMilliseconds: 2).ConfigureAwait(true);
        await task.ConfigureAwait(true);
    }

    public async Task UntilAsync(Task signal) =>
        await Eventually.UntilAsync(() => signal.IsCompleted, "the commit or save reaches its gate", () => this.Step(1), pauseMilliseconds: 2).ConfigureAwait(true);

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
        this.World.DefaultWorld.TryGetPurse(connection, out long gold, out _).Should().BeTrue();
        return gold;
    }

    /// <summary>Reads the saved row past every cache.</summary>
    public async Task<(Dictionary<int, ItemSlot> Bag, long Gold)> SavedAsync(Guid characterId)
    {
        using PersistenceStores fresh = _database.Open();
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
    public Task BreakAsync(string table, string operation) => _database.BreakAsync(table, operation);

    public Task RepairAsync(string table) => _database.RepairAsync(table);

    public Task<long> ScalarAsync(string sql) => _database.ScalarAsync(sql);

    public Task SqlAsync(string sql) => _database.ExecuteAsync(sql);

    public void Dispose()
    {
        this.Stores.Dispose();
        if (_ownsDatabase)
        {
            _database.Dispose();
        }
    }

    /// <summary>Hears what the mail tells a client.</summary>
    internal interface ISent
    {
        void Page(ulong connectionId, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs);

        void Notice(ulong connectionId, MailRequestKind request, MailResultCode result, int unread);
    }

    internal sealed class MailSink : IMailOutboundSink
    {
        private readonly Lock _gate = new();
        private readonly List<(ulong Connection, MailRequestKind Request, MailResultCode Result, int Unread)> _notices = [];
        private readonly List<(ulong Connection, MailInbox Inbox)> _pages = [];

        /// <summary>Gets or sets who hears every page and notice, in the order they go out.</summary>
        public ISent? Hears { get; set; }

        public (ulong Connection, MailRequestKind Request, MailResultCode Result, int Unread) Last(ulong connectionId)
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

        public void SendListMailReply(ulong connectionId, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs)
        {
            lock (_gate)
            {
                _pages.Add((connectionId, inbox));
                this.Hears?.Page(connectionId, page, inbox, terms, nowUnixMs);
            }
        }

        public void SendMailNoticeEvent(ulong connectionId, MailRequestKind request, MailResultCode result, int unread)
        {
            lock (_gate)
            {
                _notices.Add((connectionId, request, result, unread));
                this.Hears?.Notice(connectionId, request, result, unread);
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

        public Task SweepAsync(long finishedBeforeUnixMs, CancellationToken ct = default) => this.Seen().SweepAsync(finishedBeforeUnixMs, ct);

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

        /// <summary>Gets the id of every letter written, in the order it was written.</summary>
        public List<long> Written { get; } = [];

        public async Task DeliverAsync(MailRecord mail, long nowUnixMs, CancellationToken ct = default)
        {
            await this.Seen().DeliverAsync(mail, nowUnixMs, ct).ConfigureAwait(false);
            this.Written.Add(mail.MailId);
        }

        public Task<MailResultCode> SendAsync(MailSendCommit send, CancellationToken ct = default) =>
            this.CommitAsync(async store =>
            {
                MailResultCode result = await store.SendAsync(send, ct).ConfigureAwait(false);
                if (result == MailResultCode.Ok)
                {
                    this.Written.Add(send.Mail.MailId);
                }

                return result;
            });

        public Task<MailResultCode> ClaimAsync(MailClaimCommit claim, CancellationToken ct = default) =>
            this.CommitAsync(store => store.ClaimAsync(claim, ct));

        private async Task<MailResultCode> CommitAsync(Func<IMailStore, Task<MailResultCode>> commit)
        {
            IMailStore store = this.Seen();
            if (_release is { } release)
            {
                _release = null;
                _entered!.SetResult();
                await release.Task.ConfigureAwait(false);
            }

            MailResultCode result = await commit(store).ConfigureAwait(false);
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
