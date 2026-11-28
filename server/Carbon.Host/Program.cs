// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Identity;
using Carbon.Application.World;
using Carbon.Application.World.Entropy;
using Carbon.ConfigStore;
using Carbon.Economy;
using Carbon.Host.Configuration;
using Carbon.Host.Lifecycle;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence.Caching;
using Carbon.Infrastructure.Persistence.Postgres;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Infrastructure.Security;
using Carbon.Maps.Roads;
using Microsoft.Extensions.Logging;
using Nalix.Environment.Configuration;
using Nalix.Hosting;
using Nalix.Network.Options;
using Npgsql;

namespace Carbon.Host;

/// <summary>
/// Entry point for the Native-AOT Carbon dedicated game server host.
/// </summary>
public static class Program
{
    /// <summary>
    /// Config documents the server uses but never sends to clients: drop rates, price tunables and spawn rules are
    /// server decisions a client has no reason to see.
    /// </summary>
    private static readonly string[] s_serverOnlyDocuments = ["economy", "loot", "spawning", "traders"];

    /// <summary>Boots migrations, initializes the authoritative world, and runs listeners until shutdown.</summary>
    public static async Task<int> Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        // Ensure Nalix.Hosting's module initializer runs first so ConfigurationManager points to server.ini (not default.ini).
        _ = NetworkApplication.CreateBuilder();
        Startup.SeedDefaultNetworkOptions(ConfigurationManager.Instance);

        HostRuntimeOptions options = ConfigurationManager.Instance
            .Get<HostRuntimeOptions>()
            .WithEnvironmentOverrides(Environment.GetEnvironmentVariable);

        using ILoggerFactory loggerFactory = LoggerFactory.Create(b =>
            b.SetMinimumLevel(LogLevel.Information).AddConsole());

        ILogger logger = loggerFactory.CreateLogger("Carbon.Host");
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Loaded server configuration from {Path}.", ConfigurationManager.Instance.ConfigFilePath);
        }

        using NpgsqlDataSource? postgresSource = options.Provider == DatabaseProvider.Postgres
            ? PostgresDataSourceFactory.Create(options.ConnectionString)
            : null;
        using SqliteConnectionFactory? sqliteFactory = options.Provider == DatabaseProvider.Sqlite
            ? new SqliteConnectionFactory(options.ConnectionString)
            : null;

        return await RunWithDatabaseAsync(args, options, loggerFactory, logger, postgresSource, sqliteFactory)
            .ConfigureAwait(false);
    }

    private static async Task<int> RunWithDatabaseAsync(
        string[] args,
        HostRuntimeOptions options,
        ILoggerFactory loggerFactory,
        ILogger logger,
        NpgsqlDataSource? postgresSource,
        SqliteConnectionFactory? sqliteFactory)
    {

        IDatabaseMigrator migrator;
        IAccountStore accountStore;
        ICharacterStore characterStore;
        IChunkDeltaRepository chunkDeltaRepo;
        ITraderStockRepository traderStockRepo;
        IBuildPermissionRepository buildPermissionRepo;
        IGameplaySecretStore gameplaySecretStore;
        IRememberTokenStore rememberTokenStore;

        if (postgresSource is not null)
        {
            migrator = new PostgresSchemaMigrator(postgresSource);
            accountStore = new PostgresAccountStore(postgresSource);
            characterStore = new PostgresCharacterStore(postgresSource);
            chunkDeltaRepo = new PostgresChunkDeltaRepository(postgresSource);
            traderStockRepo = new PostgresTraderStockRepository(postgresSource);
            buildPermissionRepo = new PostgresBuildPermissionRepository(postgresSource);
            gameplaySecretStore = new PostgresGameplaySecretStore(postgresSource);
            rememberTokenStore = new PostgresRememberTokenStore(postgresSource);
        }
        else
        {
            migrator = new SqliteSchemaMigrator(sqliteFactory!);
            accountStore = new SqliteAccountStore(sqliteFactory!);
            characterStore = new SqliteCharacterStore(sqliteFactory!);
            chunkDeltaRepo = new SqliteChunkDeltaRepository(sqliteFactory!);
            traderStockRepo = new SqliteTraderStockRepository(sqliteFactory!);
            buildPermissionRepo = new SqliteBuildPermissionRepository(sqliteFactory!);
            gameplaySecretStore = new SqliteGameplaySecretStore(sqliteFactory!);
            rememberTokenStore = new SqliteRememberTokenStore(sqliteFactory!);
        }

        using PersistenceMemoryCache persistenceCache = new();
        accountStore = new CachedAccountStore(accountStore, persistenceCache.Cache);
        characterStore = new CachedCharacterStore(characterStore, persistenceCache.Cache);
        rememberTokenStore = new CachedRememberTokenStore(rememberTokenStore, persistenceCache.Cache);

        await migrator.MigrateAsync().ConfigureAwait(false);

        // ADR-026: gameplay rolls use a server-only secret (persisted per world, or injected for tests and replays),
        // never the public world seed. The secret is never logged.
        GameplayEntropy entropy = await GameplayEntropy.LoadAsync(
            gameplaySecretStore,
            options.GameplaySecret,
            options.GameplayBootSalt,
            options.TickRate,
            options.GameplayEpochSeconds).ConfigureAwait(false);

        Pbkdf2PasswordHasher hasher = new();
        SessionTransportRegistry transportRegistry = new();
        WorldOutboundSink outboundSink = new(transportRegistry, loggerFactory.CreateLogger<WorldOutboundSink>());
        // Gameplay config is server-authoritative (ADR-014): the server builds its domains from the same snapshot it
        // serves to clients, so both sides always run on identical bytes.
        ConfigRepository config = ConfigRepository.Load(ResolveConfigDirectory(options.ConfigDirectory), s_serverOnlyDocuments);
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Loaded {Count} config documents from {Directory} (manifest v{Version}).",
                config.Entries.Count,
                config.Directory,
                config.ManifestVersion);
        }

        ServerGameConfig gameData = ServerGameConfig.Load(config.Catalog);

        AuthoritativeWorld world = new(
            options.WorldSeed,
            options.TileSize,
            options.Frequency,
            options.TickRate,
            chunkDeltaRepo,
            characterStore,
            outboundSink,
            time: null,
            gameData.Needs,
            gameData.Food,
            gameData.Economy,
            ServerGameConfig.LoadStructures(config.Catalog),
            ServerGameConfig.LoadCreatures(config.Catalog),
            gameData.Progression,
            traderStock: traderStockRepo,
            entropy: entropy,
            statusEffects: gameData.StatusEffects,
            stamina: gameData.Stamina,
            logger: logger,
            roadPrewarm: new RoadPrewarmOptions(options.RoadPrewarmWorkers),
            buildPermissions: buildPermissionRepo);
        world.LoadBuildPermissions(await buildPermissionRepo.LoadAllAsync().ConfigureAwait(false));
        world.ApplyGameData(gameData.Economy, gameData.Needs, gameData.Food, gameData.Progression, gameData.StatusEffects, gameData.Stamina, gameData.Water, gameData.Props, gameData.Races);
        ServerGameConfig.BindHotReload(config, world);
        using AuthService authService = new(accountStore, characterStore, hasher, time: null, () => world.ItemRules, () => world.Progression, rememberTokenStore, () => world.Races)
        {
            DebugForgeKit = options.DebugOverrides.ForgeKit,
            DebugStarterItems = options.DebugOverrides.StarterItems,
            DebugWornGear = options.DebugOverrides.WornGear,
            DebugWornGearPercents = options.DebugOverrides.WornGearPercents,
        };

        if (options.DebugOverrides.IsActive)
        {
            string applied = world.ApplyDebugOverrides(options.DebugOverrides);
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("DEBUG world overrides active ({Overrides}); never use this host build in production.", applied);
            }
        }

        await world.InitializeFromStoreAsync().ConfigureAwait(false);

        if (args.Length > 0 && string.Equals(args[0], "--verify-boot", StringComparison.Ordinal))
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Boot verification succeeded (Provider={Provider}, Seed={Seed}, GeneratorVersion={Version}).",
                    options.Provider,
                    world.WorldSeed,
                    AuthoritativeWorld.GeneratorVersion);
            }

            return 0;
        }

        // Hot reload swaps the served manifest and the running domains together (ServerGameConfig.BindHotReload).
        using ConfigHotReloadWatcher? configWatcher = options.ConfigHotReload ? new(config, logger) : null;
        NetworkApplication app = Startup.Build(options, authService, world, outboundSink, transportRegistry, logger, config);
        await using ConfiguredAsyncDisposable appScope = app.ConfigureAwait(false);

        using CancellationTokenSource cts = new();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        // Audit TS-5: a failed tick stops the network app too, and the process exits non-zero so its supervisor restarts it.
        WorldTickHostedRunner tickRunner = new(world, loggerFactory.CreateLogger<WorldTickHostedRunner>(), cts.Cancel);

        if (logger.IsEnabled(LogLevel.Information))
        {
            string pubKeyHex = Convert.ToHexString(Nalix.Runtime.Handlers.HandshakeHandlers.ServerPublicKey.AsSpan());
            ushort activeTcpPort = options.TcpPort ?? ConfigurationManager.Instance.Get<NetworkSocketOptions>().Port;
            NetworkWebSocketOptions wsOptions = ConfigurationManager.Instance.Get<NetworkWebSocketOptions>();
            ushort activeWsPort = !options.EnableWebSocket || options.WebSocketPort == 0
                ? (ushort)0
                : options.WebSocketPort ?? wsOptions.Port;
            string activeWsPath = options.WebSocketPath ?? wsOptions.Path;
            logger.LogInformation(
                "Carbon.Host ready (Provider={Provider}, Seed={Seed}, TickRate={TickRate}Hz, TCP={TcpPort}, UDP={UdpPort}, WS={WsPort}{WsPath}, PublicKey={PublicKey}).",
                options.Provider,
                options.WorldSeed,
                options.TickRate,
                activeTcpPort,
                options.UdpPort,
                activeWsPort,
                activeWsPath,
                pubKeyHex);
        }

        return await HostLifetime.RunAsync(app.RunAsync, tickRunner, cts).ConfigureAwait(false);
    }

    /// <summary>
    /// Returns <paramref name="configured"/> when set; otherwise the <c>resources/config</c> (or a <c>config</c> folder copied
    /// next to the binaries) found from the executable directory, then from the working directory.
    /// </summary>
    private static string ResolveConfigDirectory(string configured) =>
        configured.Length > 0
            ? configured
            : GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)
                ?? GameEconomy.FindConfigDirectory(Environment.CurrentDirectory)
                ?? throw new InvalidOperationException("resources/config was not found; set CARBON_CONFIG_DIR.");
}
