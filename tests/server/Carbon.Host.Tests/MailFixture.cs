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
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging;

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

    private TaskCompletionSource? _commitEntered;
    private TaskCompletionSource? _commitRelease;

    public int CallsUnderTheWorldLock { get; private set; }

    public List<long> Written { get; } = [];

    public void Break(string table, string operation) => _database.Break(table, operation);

    public void Repair() => _database.Repair();

    public (Task Entered, TaskCompletionSource Release) HoldNextCommit()
    {
        _commitEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _commitRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
        return (_commitEntered.Task, _commitRelease);
    }

    public CarbonDatabase Stores { get; private set; } = null!;

    public WorldDirectory World { get; private set; } = null!;

    public MailService Mail { get; private set; } = null!;

    public GameEconomy Economy { get; } = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    public MailSink Sink { get; } = new();

    public LogLines Log { get; } = new();

    public ManualClock Time { get; private set; } = null!;

    public MailStore Store { get; private set; } = null!;

    public HeldModerationStore Moderation { get; private set; } = null!;

    /// <summary>The chat over the same moderation rows as the mail.</summary>
    public ChatParts Chat { get; private set; } = null!;

    public uint Sword => this.Economy.Items.ResolveId("wood_sword");

    public uint Wood => this.Economy.Items.ResolveId("wood_log");

    /// <summary>Starts a server; <paramref name="previous"/> gives it the database and clock of a stopped one.</summary>
    public static async Task<MailFixture> CreateAsync(MailFixture? previous = null)
    {
        MailFixture f = new()
        {
            Time = previous?.Time ?? new ManualClock(GuildVaultFixture.ClockStart),
            _ownsDatabase = previous is null,
            _database = previous?._database ?? TestDatabase.Create(),
        };

        f.Stores = f._database.Open();
        f.Stores.BeforeWriteHook = (table, _) =>
        {
            if (table == "mails" && f.World is not null && f.World.DefaultWorld.IsLockHeldByCurrentThread)
            {
                f.CallsUnderTheWorldLock++;
            }
        };
        f.Stores.AsyncWriteGate = async (table, _, ct) =>
        {
            if (table == "mails" && f._commitRelease is { } commitRelease)
            {
                f._commitRelease = null;
                f._commitEntered!.TrySetResult();
                await commitRelease.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };
        f.Stores.AfterWriteHook = (table, op) =>
        {
            if (table == "mails" && op == "INSERT")
            {
                f.Stores.Read(f.Written, static (snap, written) =>
                {
                    foreach (Carbon.Application.Data.Tables.Economy.MailMessage row in snap.Scan<long, Carbon.Application.Data.Tables.Economy.MailMessage>())
                    {
                        if (!written.Contains(row.MailId))
                        {
                            written.Add(row.MailId);
                        }
                    }

                    return 0;
                });
            }
        };
        f.World = new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new RecordingOutboundSink()) with
        {
            ChunkDeltaStore = f.Stores.ChunkDeltas,
            CharacterStore = f.Stores.Characters,
            WorldRows = f.Stores.WorldRows,
            Economy = f.Economy,
            FoodCatalog = LoadFood(),
            Logger = f.Log,
            Time = f.Time,
        });
        await f.World.InitializeAllFromStoreAsync().ConfigureAwait(true);
        f.Store = f.Stores.Mail;
        f.Moderation = new HeldModerationStore();
        f.Chat = new ChatParts(new ChatRules(), new SocialDesk.Recorder(), f.Moderation.Store, f.Time);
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
        CharacterRecord record = (await _database.Characters.FindByIdAsync(characterId).ConfigureAwait(true))!;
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

    public void Dispose()
    {
        this.Moderation.Dispose();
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
}
