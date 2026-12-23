// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Application.Social;
using Carbon.Application.World;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Economy;
using Carbon.Economy.Config;
using Carbon.Items.Catalog;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Primitives;

namespace Carbon.Host.Tests;

/// <summary>A server on a real SQLite database: the world directory, friends and guilds, and the guild vault (ADR-085).</summary>
internal sealed class GuildVaultFixture : IDisposable
{
    private readonly string _path;
    private readonly bool _ownsDatabase;
    private readonly Guid _account = Guid.NewGuid();
    private bool _duelsAtTheVault;

    private GuildVaultFixture(string path, bool ownsDatabase)
    {
        _path = path;
        _ownsDatabase = ownsDatabase;
    }

    public Dictionary<ulong, ulong> NetworkIds { get; } = [];

    public PersistenceStores Stores { get; private set; } = null!;

    public WorldDirectory World { get; private set; } = null!;

    public SocialService Social { get; private set; } = null!;

    public GameEconomy Economy { get; } = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    public VaultSink Sink { get; } = new();

    public Notices Lines { get; } = new();

    public Clock Time { get; private set; } = null!;

    public GuildConfig Config => this.Economy.Config.Guild;

    public GateCharacterStore Characters { get; private set; } = null!;

    public GateVaultStore Vault { get; private set; } = null!;

    public string DatabasePath => _path;

    public uint Log => this.Economy.Items.ResolveId("wood_log");

    public uint Sword => this.Economy.Items.ResolveId("wood_sword");

    public static async Task<GuildVaultFixture> CreateAsync(string? path = null, Clock? time = null, Func<GuildVaultFixture, IGuildVaultWorld>? vaultWorld = null,
        bool duelsAtTheVault = false)
    {
        GuildVaultFixture f = new(path ?? Path.Combine(Path.GetTempPath(), $"carbon-vault-{Guid.NewGuid():N}.db"), path is null)
        {
            Time = time ?? new Clock(),
            _duelsAtTheVault = duelsAtTheVault,
        };
        f.Stores = PersistenceStoreFactory.Create(DatabaseProvider.Sqlite, $"Data Source={f._path}");
        await f.Stores.Migrator.MigrateAsync().ConfigureAwait(true);
        f.Characters = new GateCharacterStore(f.Stores.Characters);
        f.Vault = new GateVaultStore(f.Stores.GuildVault);
        f.World = f.NewDirectory();
        await f.World.InitializeAllFromStoreAsync().ConfigureAwait(true);
        f.Social = new SocialService(
            new SocialRules(),
            f.Sink,
            f.Lines,
            new ChatProfanityMask([]),
            f.Stores.Social,
            () => 0L,
            time: f.Time,
            vault: f.Vault,
            vaultWorld: vaultWorld?.Invoke(f) ?? f.World,
            vaultConfig: () => f.Config);
        f.Social.LoadGuilds(await f.Stores.Social.LoadGuildsAsync().ConfigureAwait(true));
        return f;
    }

    public WorldDirectory NewDirectory() => new(this.Catalog(), template => new AuthoritativeWorldDependencies
    {
        WorldId = template.WorldId,
        WorldKind = template.WorldKind,
        GeneratorKind = template.GeneratorKind,
        WorldSeed = template.WorldSeed,
        TileSize = template.TileSize,
        Frequency = template.Frequency,
        TickRate = 30,
        ChunkDeltaStore = this.Stores.ChunkDeltas,
        CharacterStore = this.Characters,
        OutboundSink = new NullOutboundSink(),
        Economy = this.Economy,
        Logger = NullLogger.Instance,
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
            (await this.Stores.Accounts.TryCreateAsync(new AccountRecord(_account, "vault", "VAULT", Bytes32.Zero, [1], DateTimeOffset.UnixEpoch, false))
                .ConfigureAwait(true)).Should().BeTrue();
        }

        InventoryContainer container = new(PlayerInventoryLayout.TotalCapacity);
        foreach ((int slot, ItemSlot item) in bag)
        {
            container.SetSlot(slot, item);
        }

        (int x, int y) = GuildVaultWorldService.ChestTile;
        float tile = this.World.DefaultWorld.TileSize;
        CharacterRecord record = new(
            id, _account, name, 100UL, default, (x + 0.5f) * tile, (y + 1.5f) * tile, 100f, 100f, 0, InventoryBinaryCodec.Serialize(container), DateTimeOffset.UtcNow,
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
        this.Social.OnPlayerEntered(connection, record.Id, record.Name, connection);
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
        await this.Social.GuildAsync(leader, GuildAction.Create, null, "Iron Oath", "IO").ConfigureAwait(true);
        foreach ((ulong connection, string name) in members)
        {
            await this.InviteAsync(leader, connection, name).ConfigureAwait(true);
        }
    }

    public async Task InviteAsync(ulong leader, ulong connection, string name)
    {
        await this.Social.GuildAsync(leader, GuildAction.Invite, name).ConfigureAwait(true);
        this.Lines.Accept(connection);
        await this.Social.FlushAsync().ConfigureAwait(true);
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
        this.Social.GuildVaultAsync(connection, new GuildVaultRequest(action, (byte)vaultSlot, (ushort)bagSlot, (ushort)quantity, 0, gold)).AsTask();

    public async Task PumpAsync(Task task, WorldDirectory? other = null)
    {
        for (int i = 0; i < 2000 && !task.IsCompleted; i++)
        {
            this.Step(1);
            other?.StepFixedTick();
            _ = await Task.WhenAny(task, Task.Delay(2)).ConfigureAwait(true);
        }

        task.IsCompleted.Should().BeTrue("the vault command must be answered");
        await task.ConfigureAwait(true);
    }

    /// <summary>Steps until <paramref name="signal"/> completes (a commit or save that reached its gate).</summary>
    public async Task UntilAsync(Task signal)
    {
        for (int i = 0; i < 2000 && !signal.IsCompleted; i++)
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
        using PersistenceStores fresh = PersistenceStoreFactory.Create(DatabaseProvider.Sqlite, $"Data Source={_path}");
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

    public async Task<GuildVaultRecord> SavedVaultAsync()
    {
        Guid guild = (await this.Stores.Social.LoadGuildsAsync().ConfigureAwait(true)).Single().GuildId;
        return await this.Stores.GuildVault.LoadAsync(guild).ConfigureAwait(true);
    }

    public async Task ExecuteSqlAsync(string sql)
    {
        using SqliteConnection connection = new($"Data Source={_path}");
        await connection.OpenAsync().ConfigureAwait(true);
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(true);
    }

    public void Dispose()
    {
        this.Social.Dispose();
        this.Stores.Dispose();
        if (_ownsDatabase)
        {
            SqliteConnection.ClearAllPools();
            foreach (string file in new[] { _path, _path + "-wal", _path + "-shm" })
            {
                File.Delete(file);
            }
        }
    }

    internal sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 23, 1, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => this.Now;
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

        public void SendGuildVaultStatus(ulong connectionId, GuildVaultView view)
        {
            lock (_gate)
            {
                this.Statuses.Add((connectionId, view));
            }
        }

        public void SendGuildVaultLog(ulong connectionId, IReadOnlyList<GuildVaultLogEntry> lines)
        {
            lock (_gate)
            {
                this.Logs.Add((connectionId, lines));
            }
        }

        public void SendFriendList(ulong connectionId, FriendListView view)
        {
        }

        public void SendFriendPresence(ReadOnlySpan<ulong> recipientConnectionIds, string name, bool online, ulong power, byte classId, long lastOnlineUnixSeconds)
        {
        }

        public void SendGuildInfo(ulong connectionId, GuildInfoView info)
        {
        }

        public void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, string[] names, string[] tags)
        {
        }

        public void SendGuildDirectory(ulong connectionId, GuildDirectoryView view)
        {
        }

        public void SendGuildApplications(ReadOnlySpan<ulong> recipientConnectionIds, GuildApplicationsView view)
        {
        }
    }

    /// <summary>The character store, able to hold one batch save back.</summary>
    internal sealed class GateCharacterStore(ICharacterStore inner) : ICharacterStore
    {
        private TaskCompletionSource? _release;
        private TaskCompletionSource? _entered;

        public (Task Entered, TaskCompletionSource Release) HoldNextSave()
        {
            _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return (_entered.Task, _release);
        }

        public Task<IReadOnlyList<CharacterRecord>> ListByAccountAsync(Guid accountId, CancellationToken ct = default) => inner.ListByAccountAsync(accountId, ct);

        public Task<CharacterRecord?> FindByIdAsync(Guid characterId, CancellationToken ct = default) => inner.FindByIdAsync(characterId, ct);

        public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default) => inner.ExistsByNameAsync(name, ct);

        public Task<bool> TryCreateAsync(CharacterRecord character, CancellationToken ct = default) => inner.TryCreateAsync(character, ct);

        public async Task SaveBatchAsync(IReadOnlyList<CharacterRecord> characters, CancellationToken ct = default)
        {
            if (_release is { } release)
            {
                _release = null;
                _entered!.SetResult();
                await release.Task.ConfigureAwait(false);
            }

            await inner.SaveBatchAsync(characters, ct).ConfigureAwait(false);
        }
    }

    /// <summary>The vault store, able to hold a commit back or to lose its answer.</summary>
    internal sealed class GateVaultStore(IGuildVaultStore inner) : IGuildVaultStore
    {
        private TaskCompletionSource? _release;
        private TaskCompletionSource? _entered;

        public bool LoseTheAnswer { get; set; }

        public (Task Entered, TaskCompletionSource Release) HoldNextCommit()
        {
            _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return (_entered.Task, _release);
        }

        public Task<GuildVaultRecord> LoadAsync(Guid guildId, CancellationToken ct = default) => inner.LoadAsync(guildId, ct);

        public Task<IReadOnlyList<GuildVaultLogEntry>> LoadLogAsync(Guid guildId, int limit, CancellationToken ct = default) => inner.LoadLogAsync(guildId, limit, ct);

        public Task<int> CountWithdrawalsAsync(Guid guildId, Guid characterId, long sinceUnixMs, CancellationToken ct = default) =>
            inner.CountWithdrawalsAsync(guildId, characterId, sinceUnixMs, ct);

        public Task<bool> HasItemsAsync(Guid guildId, CancellationToken ct = default) => inner.HasItemsAsync(guildId, ct);

        public Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default) => inner.IsCommittedAsync(operationId, ct);

        public async Task CommitAsync(GuildVaultCommit commit, CancellationToken ct = default)
        {
            if (_release is { } release)
            {
                _release = null;
                _entered!.SetResult();
                await release.Task.ConfigureAwait(false);
            }

            await inner.CommitAsync(commit, ct).ConfigureAwait(false);
            if (this.LoseTheAnswer)
            {
                throw new IOException("The connection dropped after the commit.");
            }
        }
    }
}
