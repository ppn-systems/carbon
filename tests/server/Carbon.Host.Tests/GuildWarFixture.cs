// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.Guilds;
using Carbon.Progression.Actors;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.War;
using Carbon.Combat.War;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>The shipped worlds with guild wars attached, two or more guilds of fighters and a clock the test moves.</summary>
internal sealed class GuildWarFixture : IDisposable
{
    public const int TickRate = 30;

    private readonly TestDatabase _database;
    private readonly PersistenceStores _stores;
    private readonly TestSinks _sink;
    private readonly Dictionary<ulong, Guid> _characters = [];
    private ulong _nextConnection = 100UL;

    private GuildWarFixture(TestDatabase database, PersistenceStores stores, TestSinks? sink)
    {
        _sink = sink ?? this.Sink;
        _database = database;
        _stores = stores;
        this.Economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
        this.Characters = database.Characters;
        this.Directory = this.NewDirectory();
    }

    public TestDatabase Database => _database;

    public GameEconomy Economy { get; }

    public ICharacterStore Characters { get; }

    public IGuildWarStore Results => _stores.GuildWar;

    public FakeRoster Roster { get; } = new();

    public ManualClock Time { get; } = new();

    public StatusRecordingSink Sink { get; } = new();

    public WorldDirectory Directory { get; private set; }

    public AuthoritativeWorld Town => this.World("skyhaven");

    public AuthoritativeWorld Field => this.World("warfield");

    public GuildWarService War => this.Field.War!;

    public static async Task<GuildWarFixture> CreateAsync(DatabaseProvider provider = DatabaseProvider.Sqlite, TestSinks? sink = null)
    {
        TestDatabase database = TestDatabase.Create(provider);
        GuildWarFixture fixture = new(database, await database.OpenWithSchemaAsync().ConfigureAwait(true), sink);
        await fixture.BootAsync().ConfigureAwait(true);
        return fixture;
    }

    /// <summary>Stops the server without a word to anyone and starts it again on the same database.</summary>
    public async Task RestartAsync()
    {
        this.Directory = this.NewDirectory();
        await this.BootAsync().ConfigureAwait(true);
    }

    public AuthoritativeWorld World(string id)
    {
        this.Directory.TryGetWorld(id, out AuthoritativeWorld? world).Should().BeTrue();
        return world!;
    }

    public ulong TowerKeeperNetworkId =>
        WorldProbe.Actors(this.Town)
        .First(actor => actor.Value.Kind == EntityKind.Npc && actor.Value.ArchetypeId == WorldActorCatalog.TowerKeeper).Key;

    /// <summary>Founds a guild whose first member leads it, all joined two days ago and standing in town.</summary>
    public async Task<ulong[]> GuildAsync(string tag, int members)
    {
        GuildWarGuild guild = new(Guid.NewGuid(), $"Guild {tag}", tag);
        this.Roster.Guilds[guild.GuildId] = guild;
        ulong[] connections = new ulong[members];
        for (int i = 0; i < members; i++)
        {
            ulong connection = await this.EnterAsync($"{tag}{i}").ConfigureAwait(true);
            connections[i] = connection;
            this.Roster.Members[connection] = new GuildWarMember(
                _characters[connection],
                connection,
                guild.GuildId,
                i == 0 ? GuildRank.Leader : GuildRank.Member,
                this.Time.GetUtcNow().ToUnixTimeSeconds() - (2 * 86_400));
        }

        return connections;
    }

    public async Task<ulong> EnterAsync(string name)
    {
        ulong connection = ++_nextConnection;
        Guid accountId = Guid.NewGuid();
        _ = await _database.Accounts
            .TryCreateAsync(new AccountRecord(accountId, name.ToLowerInvariant(), name.ToUpperInvariant(), new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false))
            .ConfigureAwait(true);
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, this.Item("copper_sword"));
        bag.SetSlot(1, new ItemSlot(this.Economy.Items.ResolveId("small_health_potion"), 3));
        Vector2 at = this.Town.DefaultSpawnWorldPosition;
        CharacterRecord record = new(
            Guid.NewGuid(),
            accountId,
            name,
            100UL,
            default,
            at.X,
            at.Y,
            100_000f,
            100_000f,
            0,
            InventoryBinaryCodec.Serialize(bag),
            ManualClock.DefaultStart,
            Gold: 500L,
            WorldId: "skyhaven");
        (await this.Characters.TryCreateAsync(record).ConfigureAwait(true)).Should().BeTrue();
        this.Directory.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);
        _characters[connection] = record.Id;
        return connection;
    }

    /// <summary>The character of an earlier connection comes back, as it was last saved, on a new one.</summary>
    public async Task<ulong> ReenterAsync(ulong earlier)
    {
        CharacterRecord record = await this.SavedAsync(earlier).ConfigureAwait(true);
        ulong connection = ++_nextConnection;
        this.Directory.TryEnterWorld(connection, record).Status.Should().Be(OpStatus.Ok);
        _characters[connection] = record.Id;
        return connection;
    }

    public async Task<CharacterRecord> SavedAsync(ulong connection) =>
        (await this.Characters.FindByIdAsync(_characters[connection]).ConfigureAwait(true))!;

    public Guid CharacterId(ulong connection) => _characters[connection];

    public ItemSlot Item(string key)
    {
        uint id = this.Economy.Items.ResolveId(key);
        _ = this.Economy.Items.TryGet(id, out Carbon.Items.Definitions.ItemCatalogEntry? definition);
        return new ItemSlot(id, 1, Durability: definition?.MaxDurability ?? 0f);
    }

    public AuthoritativeWorld WorldOf(ulong connection) => this.Directory.ResolveForConnection(connection);

    public bool OnField(ulong connection) =>
        ReferenceEquals(this.WorldOf(connection), this.Field) && this.Field.Players.TryGetByConnection(connection, out _);

    public PlayerState Player(ulong connection)
    {
        this.WorldOf(connection).Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
        return state!;
    }

    public Vector2 Position(ulong connection) => this.WorldOf(connection).Simulation.Entities.GetTransform(this.Player(connection).Entity).Position;

    public HealthComponent Health(ulong connection) => this.WorldOf(connection).Simulation.Entities.GetHealth(this.Player(connection).Entity);

    public void SetHealth(ulong connection, float health) =>
        this.WorldOf(connection).Simulation.Entities.SetHealth(this.Player(connection).Entity, new HealthComponent(health, this.Health(connection).Max));

    public void Place(ulong connection, Vector2 position) =>
        this.WorldOf(connection).Simulation.Entities.SetTransform(this.Player(connection).Entity, new Transform2D(position));

    public static Vector2 Centre((int X, int Y) tile) => new((tile.X + 0.5f) * 32f, (tile.Y + 0.5f) * 32f);

    /// <summary>Ticks the battlefield, which runs the wars and their moves.</summary>
    public void Step(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.Field.StepFixedTick();
        }
    }

    public void StepSeconds(int seconds) => this.Step(seconds * TickRate);

    public async Task<GuildWarResult> CommandAsync(ulong from, GuildWarAction action, string tag = "")
    {
        Task<WorldMutationOutcome> pending = this.Directory.SubmitGuildWarCommandAsync(from, action, tag).AsTask();
        this.Step(1);
        return (GuildWarResult)(await pending.ConfigureAwait(true)).Revision;
    }

    /// <summary>Challenges, accepts, signs both guilds up and runs the clocks until the fight has begun.</summary>
    public async Task StartWarAsync(ulong[] first, ulong[] second)
    {
        (await this.CommandAsync(first[0], GuildWarAction.Challenge, this.TagOf(second[0])).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        (await this.CommandAsync(second[0], GuildWarAction.Accept).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        foreach (ulong connection in first.Concat(second))
        {
            (await this.CommandAsync(connection, GuildWarAction.SignUp).ConfigureAwait(true)).Should().Be(GuildWarResult.None);
        }

        this.StepSeconds(GuildWarRules.SignUpSeconds);
        this.StepSeconds(GuildWarRules.DeploySeconds + 1);
        this.Player(first[0]).IsProtected(this.Field.CurrentTick).Should().BeTrue("ADR-124: the war begins protected");
        // ADR-124: everyone stands up protected; the tests start once that has passed.
        this.StepSeconds(Carbon.Combat.FairFightRules.WarProtectionSeconds);
        this.Player(first[0]).Bout!.IsFighting.Should().BeTrue("the fight has begun");
    }

    public string TagOf(ulong connection) => this.Roster.Guilds[this.Roster.Members[connection].GuildId].Tag;

    public GuildWarStatusSnapshot Last(ulong connection) =>
        this.Sink.GuildWarStatuses.Last(s => s.ConnectionId == connection).Status;

    /// <summary>Puts a fighter down by the other side's hand, as a finishing hit does.</summary>
    public void Down(ulong connection)
    {
        lock (this.Field)
        {
            this.War.Fighters.DownLocked(this.Player(connection), byEnemy: true);
        }
    }

    public int Wars => this.War.Matches.Count;

    public void Dispose()
    {
        _stores.Dispose();
        _database.Dispose();
    }

    private WorldDirectory NewDirectory() => new(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, _sink) with
    {
        TickRate = TickRate,
        ChunkDeltaStore = _stores.ChunkDeltas,
        Shared = new SharedWorldState(_stores.Tower),
        CharacterStore = this.Characters,
        WorldRows = new InMemoryWorldRowsStore(characters: this.Characters, chunks: _stores.ChunkDeltas),
        Economy = this.Economy,
        Entropy = TestGameplayEntropy.Create(1337UL),
        Time = this.Time,
    });

    private async Task BootAsync()
    {
        await this.Directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
        await this.Directory.OpenGuildWarsAsync(this.Roster, this.Results).ConfigureAwait(true);
    }

    internal sealed class FakeRoster : IGuildWarRoster
    {
        public Dictionary<ulong, GuildWarMember> Members { get; } = [];

        public Dictionary<Guid, GuildWarGuild> Guilds { get; } = [];

        public Dictionary<Guid, int> Renown { get; } = [];

        public bool TryGetMember(ulong connectionId, out GuildWarMember member) => this.Members.TryGetValue(connectionId, out member);

        /// <summary>A character the roster still answers for this many more times, and then no longer.</summary>
        public (Guid Character, int Answers)? Leaving { get; set; }

        public bool TryGetMemberByCharacter(Guid characterId, out GuildWarMember member)
        {
            if (this.Leaving is { } leaving && leaving.Character == characterId)
            {
                if (leaving.Answers == 0)
                {
                    member = default;
                    return false;
                }

                this.Leaving = (characterId, leaving.Answers - 1);
            }

            foreach (GuildWarMember candidate in this.Members.Values)
            {
                if (candidate.CharacterId == characterId)
                {
                    member = candidate;
                    return true;
                }
            }

            member = default;
            return false;
        }

        public bool TryGetGuild(Guid guildId, out GuildWarGuild guild) => this.Guilds.TryGetValue(guildId, out guild);

        public bool TryGetGuildByTag(string tag, out GuildWarGuild guild)
        {
            guild = this.Guilds.Values.FirstOrDefault(g => string.Equals(g.Tag, tag, StringComparison.OrdinalIgnoreCase));
            return guild.GuildId != Guid.Empty;
        }

        public void CollectOnline(Guid guildId, List<GuildWarMember> output) => output.AddRange(this.Members.Values.Where(m => m.GuildId == guildId));

        public void AddRenown(Guid guildId, int renown) => this.Renown[guildId] = this.Renown.GetValueOrDefault(guildId) + renown;
    }
}
