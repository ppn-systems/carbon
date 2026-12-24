// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Creatures;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Identity;
using Carbon.Application.World;
using Carbon.Host.Configuration;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Networking.Session;
using Carbon.Economy;
using Carbon.Host;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Infrastructure.Security;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Progression.Characters;
using Carbon.Progression.Serialization;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Hosting;
using NSubstitute;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// A live server with one hero entered by a real client. The hero's stored bag, progression and wallet are seeded before
/// entry, so a test asks the server's own rule what a client request does.
/// </summary>
internal sealed class LiveHero : IAsyncDisposable
{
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
        SqliteCharacterStore characters = new(database);
        SqliteAccountStore accounts = new(database);
        SqliteRememberTokenStore tokens = new(database);
        LoginRateLimiter throttle = new();
        PasswordHashGate hashGate = new();
        AuthService auth = new(accounts, characters, new Pbkdf2PasswordHasher(), rememberTokens: tokens, throttle: throttle, hashGate: hashGate);
        SessionTransportRegistry transports = new();
        ushort tcpPort = FreeTcpPort();
        HostRuntimeOptions options = new()
        {
            WorldSeed = 1337UL,
            TileSize = 32f,
            Frequency = 0.0008f,
            TickRate = 30,
            WebSocketPort = 0,
            TcpPort = tcpPort,
            UdpPort = FreeUdpPort(),
        };
        string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        GameConfigStore gameConfig = GameConfigStore.Load(config);
        ServerGameConfig? farmRules = farming ? ServerGameConfig.Load(gameConfig.Catalog) : null;
        // No wandering monsters: these tests are about what the client is shown, and one beside the hero takes their strikes.
        CreatureContent creatures = CreatureContent.LoadDefault();
        creatures.Spawning.PlayerBudget = 0;
        AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
        {
            WorldSeed = options.WorldSeed,
            TileSize = options.TileSize,
            Frequency = options.Frequency,
            TickRate = options.TickRate,
            ChunkDeltaStore = new SqliteChunkDeltaStore(database),
            CharacterStore = characters,
            OutboundSink = new WorldOutboundSink(transports, NullLogger<WorldOutboundSink>.Instance),
            Economy = GameEconomy.LoadFromDirectory(config),
            Farming = farmRules?.Farming,
            FarmingOdds = farmRules?.FarmingOdds,
            Creatures = creatures,
        });
        await world.InitializeFromStoreAsync().ConfigureAwait(true);
        PasswordChangeService passwords = new(
            accounts, new Pbkdf2PasswordHasher(), tokens, throttle, hashGate, auth.Kicked, Substitute.For<IConnectionRoleTracker>(), transports);
        NetworkApplication app = Startup.Build(options, auth, world, transports, NullLogger.Instance, gameConfig, passwords: passwords);
        await app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);

        MultiplayerSession client = new(new DesktopOptions { ServerHost = "127.0.0.1", ServerTcpPort = tcpPort, CharacterName = "hero" });
        LiveHero hero = new(dbPath, database, auth, hashGate, world, app, client);
        (await client.RegisterAsync("127.0.0.1", tcpPort, "player", "password123").ConfigureAwait(true)).Succeeded.Should().BeTrue();
        (bool created, _) = await client.CreateCharacterAsync("hero", new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true);
        created.Should().BeTrue();
        Guid id = (await client.ListCharactersAsync().ConfigureAwait(true))[0].CharacterId;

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
        client.SelectHotbarSlot(0);
        await hero.StepAsync(10).ConfigureAwait(true);
        return hero;
    }

    /// <summary>Runs server ticks and client frames until <paramref name="until"/> holds, for at most <paramref name="ticks"/>.</summary>
    public async Task<bool> StepAsync(int ticks, Func<bool>? until = null)
    {
        for (int i = 0; i < ticks; i++)
        {
            this.Client.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
            this.World.StepFixedTick();
            await Task.Delay(15).ConfigureAwait(true);
            if (until?.Invoke() == true)
            {
                return true;
            }
        }

        return false;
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

    private static ushort FreeTcpPort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static ushort FreeUdpPort()
    {
        using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, 0));
        return (ushort)((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }
}
