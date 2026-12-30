// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Application.Social;
using Carbon.Application.World;
using Carbon.Application.World.Core;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy;
using Carbon.Economy.Config;
using Carbon.Economy.Vault;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>A server on a real SQLite database: the world directory, friends and guilds, and the guild vault (ADR-085).</summary>
internal sealed class GuildVaultFixture : IDisposable
{
    private readonly TestDatabase _database;
    private readonly bool _ownsDatabase;
    private readonly Guid _account = Guid.NewGuid();
    private bool _duelsAtTheVault;

    private GuildVaultFixture(TestDatabase database, bool ownsDatabase)
    {
        _database = database;
        _ownsDatabase = ownsDatabase;
    }

    public Dictionary<ulong, ulong> NetworkIds { get; } = [];

    public CarbonDatabase Stores { get; private set; } = null!;

    public WorldDirectory World { get; private set; } = null!;

    public SocialParts Social { get; private set; } = null!;

    public GameEconomy Economy { get; } = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    public VaultSink Sink { get; } = new();

    public Notices Lines { get; } = new();

    /// <summary>What the clock of a fresh fixture reads.</summary>
    public static readonly DateTimeOffset ClockStart = new(2026, 12, 23, 1, 0, 0, TimeSpan.Zero);

    public ManualClock Time { get; private set; } = null!;

    public GuildConfig Config => this.Economy.Config.Guild;

    private TaskCompletionSource? _commitEntered;
    private TaskCompletionSource? _commitRelease;
    private TaskCompletionSource? _saveEntered;
    private TaskCompletionSource? _saveRelease;

    public Guid FailCountOf { get; set; }

    public bool FailLogReads { get; set; }

    public (Task Entered, TaskCompletionSource Release) HoldNextCommit()
    {
        _commitEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _commitRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
        return (_commitEntered.Task, _commitRelease);
    }

    public (Task Entered, TaskCompletionSource Release) HoldNextSave()
    {
        _saveEntered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _saveRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
        return (_saveEntered.Task, _saveRelease);
    }

    /// <summary>The database, for a second server or the next one.</summary>
    public TestDatabase Database => _database;

    public uint Log => this.Economy.Items.ResolveId("wood_log");

    public uint Sword => this.Economy.Items.ResolveId("wood_sword");

    public static async Task<GuildVaultFixture> CreateAsync(TestDatabase? database = null, ManualClock? time = null, Func<GuildVaultFixture, IPreparedStepWorld<GuildVaultTicket>>? vaultWorld = null,
        bool duelsAtTheVault = false)
    {
        GuildVaultFixture f = new(database ?? TestDatabase.Create(), database is null)
        {
            Time = time ?? new ManualClock(ClockStart),
            _duelsAtTheVault = duelsAtTheVault,
        };
        f.Stores = f._database.Open();
        f.Stores.BeforeTaggedReadHook = (table, tag) =>
        {
            if (table != "guild_vault_log")
            {
                return;
            }

            if (tag == "log" && f.FailLogReads)
            {
                throw new IOException("The log cannot be read.");
            }

            if (f.FailCountOf != Guid.Empty && tag == f.FailCountOf.ToString("N"))
            {
                throw new IOException("The count cannot be read.");
            }
        };
        f.Stores.AsyncWriteGate = async (table, _, ct) =>
        {
            if ((table is "guild_vault_slots" or "guilds" or "guild_vault_log") && f._commitRelease is { } commitRelease)
            {
                f._commitRelease = null;
                f._commitEntered!.TrySetResult();
                await commitRelease.Task.WaitAsync(ct).ConfigureAwait(false);
            }
            else if ((table is "characters" or "world_rows") && f._saveRelease is { } saveRelease)
            {
                f._saveRelease = null;
                f._saveEntered!.TrySetResult();
                await saveRelease.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };
        f.World = f.NewDirectory();
        await f.World.InitializeAllFromStoreAsync().ConfigureAwait(true);
        f.Social = new SocialParts(
            new SocialRules(),
            f.Sink,
            f.Lines,
            new ChatProfanityMask([]),
            f.Stores.Social,
            () => 0L,
            time: f.Time,
            vault: f.Stores.GuildVault,
            vaultWorld: vaultWorld?.Invoke(f) ?? f.World.VaultSteps,
            vaultConfig: () => f.Config);
        f.Social.Load(await f.Stores.Social.Guilds.LoadGuildsAsync().ConfigureAwait(true));
        return f;
    }

    public WorldDirectory NewDirectory() => new(this.Catalog(), template => TestWorld.Dependencies(template, new TestSinks()) with
    {
        ChunkDeltaStore = this.Stores.ChunkDeltas,
        CharacterStore = this.Stores.Characters,
        WorldRows = TestWorld.EphemeralDatabase.WorldRows,
        Economy = this.Economy,
        Time = this.Time,
    });

    // Skyhaven is a town hub, where no duel starts; the duel rule is checked with the hub marked as an ordinary world.
    private WorldTemplateCatalog Catalog()
    {
        WorldTemplateCatalog embedded = WorldTemplateCatalog.LoadEmbedded();
        if (!_duelsAtTheVault)
        {
            return embedded;
        }

        using Stream stream = typeof(WorldTemplateCatalog).Assembly.GetManifestResourceNames()
            .Where(n => n.EndsWith("worlds.json", StringComparison.Ordinal))
            .Select(typeof(WorldTemplateCatalog).Assembly.GetManifestResourceStream)
            .Single()!;
        using StreamReader reader = new(stream);
        return WorldTemplateCatalog.LoadFromJson(reader.ReadToEnd().Replace("\"TownHub\"", "\"Overworld\"", StringComparison.Ordinal));
    }

    public async Task<CharacterRecord> CreateCharacterAsync(Guid id, string name, long gold, params (int Slot, ItemSlot Item)[] bag)
    {
        if (await this.Stores.Accounts.FindByIdAsync(_account).ConfigureAwait(true) is null)
        {
            (await this.Stores.Accounts.TryCreateAsync(new AccountRecord(_account, "vault", "VAULT", new PasswordVerifier(string.Empty), DateTimeOffset.UnixEpoch, false))
                .ConfigureAwait(true)).Should().BeTrue();
        }

        InventoryContainer container = new(PlayerInventoryLayout.TotalCapacity);
        foreach ((int slot, ItemSlot item) in bag)
        {
            container.SetSlot(slot, item);
        }

        (int x, int y) = GuildVaultSite.Tile;
        float tile = this.World.DefaultWorld.TileSize;
        CharacterRecord record = new(
            id, _account, name, 100UL, default, (x + 0.5f) * tile, (y + 1.5f) * tile, 100f, 100f, 0, InventoryBinaryCodec.Serialize(container), ManualClock.DefaultStart,
            Gold: gold, WorldId: "skyhaven");
        (await this.Stores.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
        return record;
    }

    /// <summary>Puts a saved character in the world and on the social roster.</summary>
    public void Enter(ulong connection, CharacterRecord record, WorldDirectory? world = null)
    {
        EnterWorldOutcome entered = (world ?? this.World).TryEnterWorld(connection, record);
        entered.Status.Should().Be(OpStatus.Ok);
        this.NetworkIds[connection] = entered.PlayerNetworkId;
        this.Social.Presence.OnPlayerEntered(connection, record.Id, record.Name, connection);
    }

    public async Task<CharacterRecord> JoinWorldAsync(ulong connection, string name, long gold = 0L, params (int Slot, ItemSlot Item)[] bag)
    {
        CharacterRecord record = await this.CreateCharacterAsync(Guid.NewGuid(), name, gold, bag).ConfigureAwait(true);
        this.Enter(connection, record);
        this.Step(4);
        return record;
    }

    public async Task FoundAsync(ulong leader, params (ulong Connection, string Name)[] members)
    {
        await this.Social.Requests.GuildAsync(leader, GuildVerb.Create, null, "Iron Oath", "IO").ConfigureAwait(true);
        foreach ((ulong connection, string name) in members)
        {
            await this.InviteAsync(leader, connection, name).ConfigureAwait(true);
        }
    }

    public async Task InviteAsync(ulong leader, ulong connection, string name)
    {
        await this.Social.Requests.GuildAsync(leader, GuildVerb.Invite, name).ConfigureAwait(true);
        this.Lines.Accept(connection);
        await this.Social.Flushing.FlushAsync().ConfigureAwait(true);
    }

    /// <summary>Sends a vault command and steps the worlds until it is answered.</summary>
    public async Task<GuildVaultView> SendAsync(
        ulong connection,
        GuildVaultAction action,
        int vaultSlot = byte.MaxValue,
        int bagSlot = ushort.MaxValue,
        int quantity = 0,
        long gold = 0L,
        WorldDirectory? other = null)
    {
        Task task = this.Start(connection, action, vaultSlot, bagSlot, quantity, gold);
        await this.PumpAsync(task, other).ConfigureAwait(true);
        return this.Sink.Last(connection);
    }

    public Task Start(ulong connection, GuildVaultAction action, int vaultSlot = byte.MaxValue, int bagSlot = ushort.MaxValue, int quantity = 0, long gold = 0L) =>
        this.Social.Requests.VaultAsync(connection, action, (byte)vaultSlot, (ushort)bagSlot, (ushort)quantity, gold: gold).AsTask();

    public async Task PumpAsync(Task task, WorldDirectory? other = null)
    {
        await Eventually.UntilAsync(() => task.IsCompleted, "the vault command must be answered", () =>
            {
                this.Step(1);
                other?.StepFixedTick();
            }, pauseMilliseconds: 2).ConfigureAwait(true);
        await task.ConfigureAwait(true);
    }

    /// <summary>Steps until <paramref name="signal"/> completes (a commit or save that reached its gate).</summary>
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

    public async Task<GuildVaultRecord> SavedVaultAsync()
    {
        Guid guild = (await this.Stores.Social.Guilds.LoadGuildsAsync().ConfigureAwait(true)).Single().GuildId;
        return await this.Stores.GuildVault.LoadAsync(guild).ConfigureAwait(true);
    }

    public void Dispose()
    {
        this.Social.Dispose();
        if (_ownsDatabase)
        {
            _database.Dispose();
        }
    }

    internal sealed class Notices : ISystemNoticeService
    {
        private readonly Dictionary<ulong, Action<bool>> _offers = [];

        public List<(ulong Connection, SystemNoticeKind Kind)> Sent { get; } = [];

        public void Notify(ulong connectionId, SystemNoticeKind kind, params string[] args) => this.Sent.Add((connectionId, kind));

        public void Announce(string text)
        {
        }

        public uint Offer(ulong connectionId, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> answer, params string[] args)
        {
            _offers[connectionId] = answer;
            return (uint)connectionId;
        }

        public void Accept(ulong connectionId) => _offers[connectionId](true);
    }

    internal sealed class VaultSink : ISocialOutboundSink
    {
        private readonly Lock _gate = new();

        public List<(ulong Connection, GuildVaultView View)> Statuses { get; } = [];

        public List<(ulong Connection, IReadOnlyList<GuildVaultLogEntry> Lines)> Logs { get; } = [];

        public GuildVaultView Last(ulong connectionId)
        {
            lock (_gate)
            {
                return this.Statuses.Last(s => s.Connection == connectionId).View;
            }
        }

        public void SendGuildVaultChangedEvent(ulong connectionId, GuildVaultView view)
        {
            lock (_gate)
            {
                this.Statuses.Add((connectionId, view));
            }
        }

        public void SendGuildVaultLogChangedEvent(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines)
        {
            lock (_gate)
            {
                this.Logs.Add((connectionId, lines));
            }
        }

        public void SendFriendListChangedEvent(ulong connectionId, FriendListView view)
        {
        }

        public void SendFriendPresenceChangedEvent(ReadOnlySpan<ulong> recipientConnectionIds, FriendWire shown)
        {
        }

        public void SendGuildChangedEvent(ulong connectionId, GuildInfoView info)
        {
        }

        public void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, GuildTagWire[] tags)
        {
        }

        public void SendGuildDirectory(ulong connectionId, GuildDirectoryView view)
        {
        }

        public void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view)
        {
        }
    }
}
