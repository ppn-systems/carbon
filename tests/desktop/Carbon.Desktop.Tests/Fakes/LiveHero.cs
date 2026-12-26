// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.Clock;
using System;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Creatures;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Identity;
using Carbon.Application.World;
using Carbon.Host.Configuration;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Live;
using Carbon.Economy;
using Carbon.Host;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Infrastructure.Security;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Progression.Characters;
using Carbon.Progression.Serialization;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Hosting;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// A live server with one hero entered by a real client. The hero's stored bag, progression and wallet are seeded before
/// entry, so a test asks the server's own rule what a client request does. It runs one overworld, stepped by hand;
/// <see cref="LiveWorld"/> is the whole server, for scenarios between two heroes.
/// </summary>
internal sealed class LiveHero : IAsyncDisposable
{
    private const int PauseMilliseconds = 15;

    private readonly string _dbPath;
    private readonly SqliteConnectionFactory _database;
    private readonly AuthService _auth;
    private readonly PasswordHashGate _hashGate;
    private readonly NetworkApplication _app;

    private LiveHero(string dbPath, SqliteConnectionFactory database, AuthService auth, PasswordHashGate hashGate, AuthoritativeWorld world, NetworkApplication app, MultiplayerSession client)
    {
        _dbPath = dbPath;
        _database = database;
        _auth = auth;
        _hashGate = hashGate;
        this.World = world;
        _app = app;
        this.Client = client;
    }

    public AuthoritativeWorld World { get; }

    public MultiplayerSession Client { get; }

    public static async Task<LiveHero> EnterAsync(Action<InventoryContainer> bag, Action<CharacterProgressionState>? progression = null, ulong power = 100UL, bool farming = false)
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-hero-{Guid.NewGuid():N}.db");
        SqliteConnectionFactory database = new($"Data Source={dbPath}");
        await new SqliteSchema(database).EnsureAsync().ConfigureAwait(true);
        SqlCharacterStore characters = new(new SqliteDatabase(database));
        SqlAccountStore accounts = new(new SqliteDatabase(database));
        SqlRememberTokenStore tokens = new(new SqliteDatabase(database));
        Pbkdf2PasswordHasher hasher = new();
        LoginAttemptGate attempts = new(new LoginRateLimiter(), new ManualClock());
        PasswordHashGate hashGate = new();
        AuthService auth = new(accounts, characters, hasher, rememberTokens: tokens, attempts: attempts, hashGate: hashGate);
        SessionTransportRegistry transports = new();
        ushort tcpPort = LiveServer.FreeTcpPort();
        HostRuntimeOptions file = new() { WorldSeed = 1337UL, TileSize = 32f, Frequency = 0.0008f };
        ListenerSettings listeners = new()
        {
            WebSocketPort = 0,
            TcpPort = tcpPort,
            UdpPort = LiveServer.FreeUdpPort(),
        };
        string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        GameConfigStore gameConfig = GameConfigStore.Load(config);
        ServerGameConfig? farmRules = farming ? ServerGameConfig.Load(gameConfig.Catalog) : null;
        // No wandering monsters: these tests are about what the client is shown, and one beside the hero takes their strikes.
        CreatureContent creatures = CreatureContent.LoadDefault();
        creatures.Spawning.PlayerBudget = 0;
        WorldDirectory worlds = TestWorld.CreateDirectoryOfOne(global::Carbon.Host.Program.CreateWorldSinks(new StreamSender(transports, NullLogger<StreamSender>.Instance), NullLogger.Instance), d => d with
        {
            WorldSeed = file.WorldSeed,
            TileSize = file.TileSize,
            Frequency = file.Frequency,
            TickRate = FixedTickClock.WorldTickRate,
            ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(database)),
            CharacterStore = characters,
            Economy = GameEconomy.LoadFromDirectory(config),
            Farming = farmRules?.Farming,
            FarmingOdds = farmRules?.FarmingOdds,
            Creatures = creatures,
        });
        AuthoritativeWorld world = worlds.DefaultWorld;
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        PasswordChangeService passwords = new(
            accounts, hasher, tokens, attempts, hashGate, auth.Kicked, transports);
        NetworkApplication app = Startup.Build(listeners, auth, worlds, transports, NullLogger.Instance, gameConfig, passwords: passwords);
        await app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);

        MultiplayerSession client = new(new DesktopOptions { ServerHost = "127.0.0.1", ServerTcpPort = tcpPort, CharacterName = "hero" });
        LiveHero hero = new(dbPath, database, auth, hashGate, world, app, client);
        Guid id = await LiveHeroClient.CreateCharacterAsync(client, tcpPort, "player", "hero").ConfigureAwait(true);

        CharacterRecord record = (await characters.FindByIdAsync(id).ConfigureAwait(true))!;
        InventoryContainer items = new(PlayerInventoryLayout.TotalCapacity);
        bag(items);
        CharacterProgressionState state = new();
        progression?.Invoke(state);
        await characters.SaveBatchAsync([record with
        {
            Power = power,
            InventoryBlob = InventoryBinaryCodec.Serialize(items),
            ProgressionBlob = CharacterProgressionBinaryCodec.Serialize(state),
        }]).ConfigureAwait(true);

        (bool entered, _) = await client.EnterWorldAsync(id).ConfigureAwait(true);
        entered.Should().BeTrue();
        client.Bag.SelectHotbarSlot(0);
        await hero.StepAsync(10).ConfigureAwait(true);
        return hero;
    }

    /// <summary>Runs server ticks and client frames until <paramref name="until"/> holds: <see langword="false"/> if it never does.</summary>
    public async Task<bool> StepUntilAsync(Func<bool> until)
    {
        await this.StepAsync(1).ConfigureAwait(true);
        return await Eventually.HoldsAsync(until, this.Step, PauseMilliseconds).ConfigureAwait(true);
    }

    /// <summary>Runs <paramref name="ticks"/> server ticks and client frames.</summary>
    public async Task StepAsync(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.Step();
            await Task.Delay(PauseMilliseconds).ConfigureAwait(true);
        }
    }

    private void Step()
    {
        this.Client.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
        this.World.StepFixedTick();
    }

    public async ValueTask DisposeAsync()
    {
        await this.Client.DisposeAsync().ConfigureAwait(true);
        await _app.DeactivateAsync(CancellationToken.None).ConfigureAwait(true);
        await _app.DisposeAsync().ConfigureAwait(true);
        _auth.Dispose();
        _hashGate.Dispose();
        _database.Dispose();
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }
}
