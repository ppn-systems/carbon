// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Simulation.Clock;
using Carbon.Application.Achievements;
using Carbon.Progression.Achievements;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Identity;
using Carbon.Application.Permissions;
using Carbon.Application.Social;
using Carbon.Application.World;
using Carbon.Abstractions.World;
using Carbon.Application.World.Entropy;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding;
using Carbon.Creatures;
using Carbon.Economy;
using Carbon.Host.Composition;
using Carbon.Host.Configuration;
using Carbon.Host.Identity;
using Carbon.Host.Lifecycle;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence;
using Carbon.Infrastructure.Security;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Worlds;
using Microsoft.Extensions.Logging;
using Nalix.Environment.Configuration;
using Nalix.Hosting;
using Nalix.Network.Options;

namespace Carbon.Host;

/// <summary>
/// Entry point for the Native-AOT Carbon dedicated game server host.
/// </summary>
public static class Program
{
    /// <summary>
    /// Config documents the server uses but never sends to clients: drop rates, Lucky Wheel roll weights, price tunables,
    /// and spawn rules are server decisions a client has no reason to see.
    /// </summary>
    internal static readonly string[] ServerOnlyDocuments = ["chat", "economy", "farming_odds", "fishing", "loot", "lucky_wheel_odds", "pets", "props", "rift", "roles", "seasons", "spawning", "tower", "traders", "treasure", "weather", "world_boss"];

    /// <summary>Documents that are the operator's own: a mod cannot overlay them.</summary>
    internal static readonly string[] OperatorDocuments = ["roles"];

    /// <summary>Checks the database schema, initializes the authoritative world, and runs listeners until shutdown.</summary>
    public static Task<int> Main(string[] args) => RunAsync(args, static world => world);

    /// <summary>
    /// <see cref="Main"/> with <paramref name="tickLoop"/> wrapping the world the tick runner drives, so that
    /// <c>tools/load-bots</c> can time the ticks of this host.
    /// </summary>
    internal static async Task<int> RunAsync(string[] args, Func<IWorldSimulationLoop, IWorldSimulationLoop> tickLoop)
    {
        ArgumentNullException.ThrowIfNull(args);

        // Ensure Nalix.Hosting's module initializer runs first so ConfigurationManager points to server.ini (not default.ini).
        _ = NetworkApplication.CreateBuilder();
        Startup.SeedDefaultNetworkOptions(ConfigurationManager.Instance);

        HostRuntimeOptions options = ConfigurationManager.Instance.Get<HostRuntimeOptions>()
                                                                  .WithOverrides(Environment
                                                                  .GetEnvironmentVariable, args);

        if (options.Singleplayer && (string.IsNullOrWhiteSpace(options.SingleplayerSecret) || options.SingleplayerSecret.Length < 16))
        {
            await Console.Error.WriteLineAsync("Singleplayer mode requires CARBON_SINGLEPLAYER_SECRET (at least 16 characters).").ConfigureAwait(false);
            return 2;
        }

        OperationsOptions operations = OperationsOptions.FromEnvironment(Environment.GetEnvironmentVariable);
        using ILoggerFactory loggerFactory = LoggerFactory.Create(b =>
            b.SetMinimumLevel(operations.LogLevel).AddSimpleConsole(console =>
            {
                console.UseUtcTimestamp = true;
                console.TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z' ";
            }));

        ILogger logger = loggerFactory.CreateLogger("Carbon.Host");

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Loaded server configuration from {Path}.", ConfigurationManager.Instance.ConfigFilePath);
        }

        // Before the stores and freed after them: a second SIGTERM while they close must not end the process. Until the
        // countdown exists, and after its one notice, the signal cancels the stop, which the run then finds cancelled.
        using CancellationTokenSource cts = new();
        StopCountdown? countdown = null;
        using IDisposable terminationSignal = TerminationSignal.Register(cts, logger, () => countdown?.TryTerminate(operations.StopNoticeSeconds) == true);

        // A local world is one SQLite file that the host holds in memory and writes whole, so only one host may have it.
        // Taken before the database is touched and declared before the stores, so it is freed after their last write.
        bool isLocalWorld = options.Singleplayer && options.Provider == Carbon.Abstractions.Persistence.DatabaseProvider.Sqlite;
        using System.IO.FileStream? worldLock = isLocalWorld
            ? await WorldLock.TryAcquireAsync(options.ConnectionString, WorldLock.OldHostWait).ConfigureAwait(false)
            : null;
        if (isLocalWorld && worldLock is null)
        {
            await Console.Error.WriteLineAsync("This world is already open in another game.").ConfigureAwait(false);
            return WorldLock.AlreadyOpenExitCode;
        }

        using PersistenceStores stores = PersistenceStoreFactory.Create(options.Provider, options.ConnectionString);
        try
        {
            await stores.Schema.EnsureAsync().ConfigureAwait(false);
        }
        catch (Carbon.Abstractions.Persistence.SchemaVersionException refused)
        {
            // ADR-119 D2: the operator's data is never changed or deleted to make room.
            await Console.Error.WriteLineAsync(refused.Message).ConfigureAwait(false);
            return Carbon.Abstractions.Persistence.SchemaVersionException.ExitCode;
        }

        // ADR-128: the stored chunks fit only the terrain they were made on. Checked before anything reads or writes the world.
        Carbon.Abstractions.Persistence.WorldSettingsRecord terrain = new(options.WorldSeed, options.Frequency, options.TileSize);
        try
        {
            Carbon.Abstractions.Persistence.WorldSettingsMismatchException.ThrowIfDifferent(
                await stores.WorldSettings.GetOrCreateAsync(terrain).ConfigureAwait(false), terrain);
        }
        catch (Carbon.Abstractions.Persistence.WorldSettingsMismatchException refused)
        {
            await Console.Error.WriteLineAsync(refused.Message).ConfigureAwait(false);
            return Carbon.Abstractions.Persistence.WorldSettingsMismatchException.ExitCode;
        }

        // ADR-026: gameplay rolls use a server-only secret (persisted per world, or injected for tests and replays),
        // never the public world seed. The secret is never logged.
        GameplayEntropy entropy = await GameplayEntropy.LoadAsync(
            stores.GameplaySecrets,
            options.GameplaySecret,
            options.GameplayBootSalt,
            FixedTickClock.WorldTickRate,
            options.GameplayEpochSeconds).ConfigureAwait(false);

        Pbkdf2PasswordHasher hasher = new();
        SessionTransportRegistry transportRegistry = new();
        WorldOutboundSink outboundSink = new(transportRegistry, loggerFactory.CreateLogger<WorldOutboundSink>());

        // Gameplay config is server-authoritative (ADR-014): the server builds its domains from the same snapshot it
        // serves to clients, so both sides always run on identical bytes. Community mods (ADR-069) overlay cleanly on top.
        string configDir = ResolveConfigDirectory(options.ConfigDirectory);
        string? modsDir = ModDirectoryLocator.Resolve(options.ModsDirectory, configDir);
        GameConfigStore config = GameConfigStore.Load(configDir, ServerOnlyDocuments, modsDir, operatorDocuments: OperatorDocuments);
        HostModdingComposition.LogLoadedConfigAndMods(config, logger);

        ServerGameConfig gameData = ServerGameConfig.Load(config.Catalog);
        CreatureContent creatureContent = gameData.Creatures;
        StructureCatalog structureCatalog = ServerGameConfig.LoadStructures(config.Catalog);
        WorldTemplateCatalog worldCatalog = WorldTemplateCatalogLoader.Load(config.Catalog);

        ChatRules chatRules = ChatRulesLoader.Load(config.Catalog);
        ChatProfanityMask nameMask = new(chatRules.MaskedWords);
        ShutdownDoors doors = new();

        WorldDirectory world = new(worldCatalog, template => new AuthoritativeWorldDependencies
        {
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.WorldKind != Carbon.Contracts.Common.WorldKind.TownHub ? options.WorldSeed : template.WorldSeed,
            TileSize = options.TileSize,
            Frequency = template.WorldKind != Carbon.Contracts.Common.WorldKind.TownHub ? options.Frequency : template.Frequency,
            TickRate = FixedTickClock.WorldTickRate,
            ChunkDeltaStore = stores.ChunkDeltas,
            CharacterStore = stores.Characters,
            OutboundSink = outboundSink,
            NeedsConfig = gameData.Needs,
            FoodCatalog = gameData.Food,
            Economy = gameData.Economy,
            StructureCatalog = structureCatalog,
            Creatures = creatureContent,
            Progression = gameData.Progression,
            TraderStock = stores.TraderStocks,
            Entropy = entropy,
            StatusEffects = gameData.StatusEffects,
            Stamina = gameData.Stamina,
            Logger = logger,
            BuildPermissions = stores.BuildPermissions,
            NameMask = nameMask,
            ClosedArrivalGround = !options.Singleplayer,
            BountyStore = stores.Bounties,
            CodexStore = stores.Codex,
            TreasureStore = stores.TreasureHunts,
            FarmPlots = stores.FarmPlots,
            Farming = gameData.Farming,
            FarmingOdds = gameData.FarmingOdds,
            TowerStore = stores.Tower,
            RiftStore = stores.Rift,
            Skills = gameData.Skills,
            Npcs = gameData.Npcs,
            Weather = gameData.Weather,
            Quests = gameData.Quests,
            Doors = doors,
            Time = TimeProvider.System,
            PropRegrowth = gameData.Props,
        });
        foreach (AuthoritativeWorld instance in world.Worlds)
        {
            instance.LoadBuildPermissions(await stores.BuildPermissions.LoadAllAsync().ConfigureAwait(false));
        }

        // ADR-058: chat routes outside the world lock; the world answers Nearby lookups on its tick and feeds the roster.
        ChatEvidenceLog chatEvidence = new();
        ChatParts chat = new(
            chatRules,
            outboundSink,
            stores.ChatModeration,
            () => world.CurrentTick,
            logger: logger,
            fees: world,
            evidence: chatEvidence);

        // ADR-060: friends and guilds route outside the world lock too; guilds are loaded once and kept in memory, and
        // the Guild chat channel asks them for its recipients. The founding cost comes from economy.json.
        using SocialService social = new(
            new SocialRules(),
            outboundSink,
            chat.Notices,
            nameMask,
            stores.Social,
            () => world.DefaultWorld.GuildCreateGold,
            blocks: chat.BlockLists,
            gold: world,
            logger: logger,
            vault: stores.GuildVault,
            vaultWorld: world,
            vaultConfig: () => world.DefaultWorld.GuildConfig,
            characters: stores.Characters);

        social.LoadGuilds(await stores.Social.LoadGuildsAsync().ConfigureAwait(false));
        social.LoadGuildApplications(await stores.Social.LoadGuildApplicationsAsync().ConfigureAwait(false));

        await world.AttachGuildWarAsync(social, stores.GuildWar).ConfigureAwait(false);

        // ADR-101: parties live in memory and span every world; the directory steps them after the worlds.
        Carbon.Application.Parties.PartyParts party = new(
            new Carbon.Application.Parties.PartyRules(),
            outboundSink,
            chat.Notices,
            connectionId => world.ResolveForConnection(connectionId).WorldId,
            chat.BlockLists);
        world.AttachParties(party.Roster, party.Heartbeat);

        // ADR-086: the auction house keeps its state in the store; only its world steps run on the tick.
        Carbon.Application.Auction.AuctionService auction = new(
            stores.Auction,
            world,
            outboundSink,
            () => world.DefaultWorld.AuctionTerms,
            logger);

        // ADR-108: one ledger of achievements and titles for every world, fed by the worlds, friends and guilds.
        AchievementCatalog achievementCatalog = config.Catalog.TryGet(AchievementCatalog.DocumentName, out ConfigCatalogEntry? achievementsEntry)
            ? AchievementCatalog.LoadFromJson(System.Text.Encoding.UTF8.GetString(achievementsEntry.Utf8.Span))
            : AchievementCatalog.LoadEmbedded();
        AchievementBook achievementBook = new(achievementCatalog);
        AchievementAnnouncer achievementAnnouncer = new(outboundSink, chat.Notices, social);
        AchievementStorage achievementStorage = new(
            achievementBook,
            achievementAnnouncer,
            achievementCatalog,
            stores.Achievements,
            new StoredAchievementHistory(stores.Codex, stores.Tower, creatureContent.Catalog),
            logger);
        AchievementLedger achievements = new(
            achievementBook, achievementStorage, achievementAnnouncer, world.DefaultWorld.Progression.GetEquivalentStage);
        world.Achievements = achievements;
        world.AchievementStorage = achievementStorage;
        social.Achievements = achievements;

        // ADR-110: letters live in the store; only their world steps run on the tick.
        Carbon.Application.Mail.MailService mail = new(
            stores.Mail,
            world,
            outboundSink,
            stores.ChatModeration,
            chatRules.MaskedWords,
            () => world.DefaultWorld.MailTerms,
            name => chat.Roster.TryFindOnlinePlayer(name, out Carbon.Abstractions.Commands.OnlinePlayerEntry found) ? found.ConnectionId : 0UL,
            logger);
        world.AttachSystemMail(mail);

        world.Notices = chat.Notices;
        world.BlockList = chat.BlockLists;
        ChatRouter chatRouter = chat.Router(world, social, party.Roster);
        world.Presence = new PlayerPresenceFanout(chat.Presence, social, achievements, party.Presence);
        world.ApplyGameData(gameData.Economy, gameData.Needs, gameData.Food, gameData.Progression, gameData.StatusEffects, gameData.Stamina, gameData.Water, gameData.Props, gameData.Races, gameData.Harvest, gameData.Skills);

        HostModdingRuntime modding = HostModdingComposition.Create(config, world, chat.Notices, outboundSink, entropy, logger);

        ServerGameConfig.BindHotReload(config, world);
        SingleplayerAuthOptions singleplayerAuth = options.Singleplayer
            ? new SingleplayerAuthOptions(true, options.SingleplayerSecret)
            : SingleplayerAuthOptions.Disabled;

        RoleCatalog roleCatalog = RoleCatalogLoader.Load(config.Catalog);
        RoleCommandAuthorization commandAuthorization = new(roleCatalog);
        ConnectionRoleTracker roleTracker = new(
            commandAuthorization,
            singleplayerAllowCheats: options.Singleplayer && options.SingleplayerAllowCheats,
            ownerAccountsCsv: options.OwnerAccounts,
            privilegeSink: new TransportPrivilegeSink(transportRegistry));
        world.ConfigureAccessPolicy(options.Singleplayer, options.SingleplayerDefaultGameMode, roleTracker, roleTracker);

        // Sign-in and password change count wrong passwords together and hash behind one gate.
        LoginAttemptGate signInAttempts = new(new LoginRateLimiter(options.MaxRegistrationsPerAddress), TimeProvider.System);
        using PasswordHashGate hashGate = new();
        using AuthService authService = new(
            stores.Accounts,
            stores.Characters,
            hasher, time: null,
            () => world.DefaultWorld.ItemRules,
            () => world.DefaultWorld.Progression,
            stores.RememberTokens,
            () => world.DefaultWorld.Races, singleplayerAuth,
            options.MaxRegistrationsPerAddress, signInAttempts, hashGate, logger)
        {
            Doors = doors,
            DebugKit = new DebugStarterKit
            {
                ForgeKit = options.DebugOverrides.UseForgeKit,
                PetKit = options.DebugOverrides.UsePetKit,
                StarterItems = options.DebugOverrides.StarterItems,
                WornGear = options.DebugOverrides.UseWornGear,
                WornGearPercents = options.DebugOverrides.WornGearPercents,
                ArmorFxLevel = options.DebugOverrides.ArmorFxLevel,
                ArmorFxLines = options.DebugOverrides.ArmorFxLines,
            },
        };

        if (options.DebugOverrides.IsActive)
        {
            string applied = world.ApplyDebugOverrides(options.DebugOverrides);
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("DEBUG world overrides active ({Overrides}); never use this host build in production.", applied);
            }
        }

        await world.InitializeAllFromStoreAsync().ConfigureAwait(false);
        HostModdingComposition.EmitWorldStarted(modding, world);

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

        // Before anybody can connect: until the account exists, any client could register an owner's name (ADR-137).
        if (!options.Singleplayer)
        {
            string settingsDirectory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(ConfigurationManager.Instance.ConfigFilePath))!;
            await new OwnerAccountProvisioner(stores.Accounts, hasher, new OwnerPasswordFile(settingsDirectory), TimeProvider.System, logger)
                .ProvisionAsync(OwnerAccountList.Parse(options.OwnerAccounts))
                .ConfigureAwait(false);
        }

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };
        ServerTexts texts = ServerTexts.Load();
        countdown = new(
            line => chat.Moderator.BroadcastAnnouncement(string.Empty, line),
            cts.Cancel,
            doors,
            texts.Lines("server.stop_in"),
            texts.Lines("server.stop_cancelled"),
            TimeProvider.System);

        TickStatistics statistics = new(FixedTickClock.WorldTickRate, TimeProvider.System);
        world.FlushObserver = statistics;
        HeartbeatFile? heartbeat = options.Singleplayer
            ? null
            : new HeartbeatFile(statistics, HeartbeatFile.DefaultPath, logger, TimeProvider.System);
        ServerStatusReporter status = new(
            statistics,
            () =>
            {
                List<Carbon.Abstractions.Commands.OnlinePlayerEntry> players = [];
                chat.Roster.CollectOnlinePlayers(players);
                return players.Count;
            },
            () => transportRegistry.ResolveHub()?.Count ?? 0,
            () => world.PendingSaveCount + social.QueuedSaveCount,
            logger,
            TimeProvider.System);

        Carbon.Infrastructure.Persistence.Sqlite.SqliteBackup? backup =
            stores.CreateSqliteBackup(operations.BackupDirectory, operations.BackupKeep, TimeProvider.System);
        if (backup is null && operations.BackupInterval > TimeSpan.Zero)
        {
            logger.LogWarning("CARBON_BACKUP_INTERVAL_MINUTES does nothing with PostgreSQL; schedule pg_dump instead (docs/persistence.md).");
        }

        DatabaseBackupService backups = new(
            backup is null ? null : backup.WriteAsync,
            async ct =>
            {
                await world.FlushDirtyPersistenceAsync(ct).ConfigureAwait(false);
                await social.FlushAsync().ConfigureAwait(false);
            },
            texts,
            logger,
            operations.BackupInterval,
            TimeProvider.System);

        chatEvidence.AccountOfConnection = connectionId =>
            roleTracker.TryGetCaller(connectionId, string.Empty, out Carbon.Abstractions.Permissions.CommandCaller? caller) ? caller!.AccountId : Guid.Empty;
        (CommandDispatcher commandDispatcher, ParentProcessWatchdog parentWatchdog) = HostCommandComposition.Create(
            options,
            world,
            chat,
            outboundSink,
            commandAuthorization,
            roleTracker,
            stores.Accounts,
            stores.RememberTokens,
            transportRegistry,
            config,
            cts,
            logger,
            modding,
            authService.Kicked,
            countdown,
            status,
            backups,
            chatEvidence);
        using ParentProcessWatchdog watchdogScope = parentWatchdog;
        HostModdingComposition.BindHotReload(config, modding, world, chat.Roster, commandDispatcher, FixedTickClock.WorldTickRate, logger);

        // Hot reload swaps the served manifest and the running domains together; watched once every step is registered.
        using ConfigHotReloadWatcher? configWatcher = options.ConfigHotReload ? new(config, logger) : null;

        PasswordChangeService passwords = new(
            stores.Accounts,
            hasher,
            stores.RememberTokens,
            signInAttempts,
            hashGate,
            authService.Kicked,
            transportRegistry,
            logger: logger,
            singleplayer: singleplayerAuth);

        NetworkApplication app = Startup.Build(
            options,
            authService,
            world,
            transportRegistry,
            logger,
            config,
            cts.Token,
            new ChatRequestPorts(chatRouter, chat.BlockLists, chat.Answers),
            social,
            roleTracker,
            commandDispatcher,
            chat.Roster,
            auction,
            party.Service,
            mail,
            passwords: passwords,
            commandAnswers: outboundSink);
        await using ConfiguredAsyncDisposable appScope = app.ConfigureAwait(false);

        // Audit TS-5: a failed tick stops the network app too, and the process exits non-zero so its supervisor restarts it.
        WorldTickRunner tickRunner = new(tickLoop(world), loggerFactory.CreateLogger<WorldTickRunner>(), cts.Cancel, social.FlushAsync, social.FlushAllAsync)
        {
            Statistics = statistics,
        };

        ushort activeTcpPort = options.TcpPort ?? ConfigurationManager.Instance.Get<NetworkSocketOptions>().Port;
        if (logger.IsEnabled(LogLevel.Information))
        {
            NetworkWebSocketOptions wsOptions = ConfigurationManager.Instance.Get<NetworkWebSocketOptions>();

            logger.LogInformation(
                "Carbon.Host ready (Provider={Provider}, Seed={Seed}, TickRate={TickRate}Hz, TCP={TcpPort}, UDP={UdpPort}, WS={WsPort}{WsPath}, PublicKey={PublicKey}).",
                options.Provider,
                options.WorldSeed,
                FixedTickClock.WorldTickRate,
                activeTcpPort,
                options.UdpPort,
                !options.EnableWebSocket || options.WebSocketPort == 0 ? (ushort)0 : options.WebSocketPort ?? wsOptions.Port,
                options.WebSocketPath ?? wsOptions.Path,
                Convert.ToHexString(Nalix.Runtime.Handlers.HandshakeHandlers.ServerPublicKey.AsSpan()));
        }

        if (options.Singleplayer)
        {
            await Console.Out.WriteLineAsync($"CARBON_HOST_READY tcp={activeTcpPort} udp={options.UdpPort}").ConfigureAwait(false);
            await Console.Out.FlushAsync().ConfigureAwait(false);
        }

        if (!options.Singleplayer)
        {
            _ = new ServerConsoleCommandLoop(commandDispatcher, commandAuthorization, logger).StartBackground(cts.Token);
        }

        Task operationsLoop = OperationsLoop.RunAsync(countdown, status, heartbeat, backups, logger, cts.Token);
        int exitCode = await HostLifetime.RunAsync(app.RunAsync, tickRunner, cts).ConfigureAwait(false);
        await operationsLoop.ConfigureAwait(false);
        return exitCode;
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
