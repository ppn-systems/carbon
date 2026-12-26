// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Net.Sockets;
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
using Carbon.Application.World.Bounties;
using Carbon.Application.World.Hosting;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Sinks;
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
using Carbon.Host.Networking.Sinks;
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

    /// <summary>The sinks a world sends through, over the live connections of <paramref name="sender"/>.</summary>
    /// <param name="sender">The live connections.</param>
    /// <param name="datagramLogger">Datagram send failures.</param>
    internal static WorldSinks CreateWorldSinks(StreamSender sender, ILogger datagramLogger)
    {
        return new WorldSinks
        {
            Entities = new EntityReplicationSink(sender, new DatagramSender(datagramLogger, TimeProvider.System)),
            Mutations = new WorldMutationSink(sender),
            Combat = new CombatEventSink(sender),
            Statuses = new StatusEffectSink(sender),
            Players = new PlayerStateSink(sender),
            Fishing = new FishingOutboundSink(sender),
            Quests = new QuestOutboundSink(sender),
            Treasure = new TreasureOutboundSink(sender),
            Defences = new DefenceOutboundSink(sender),
            Rifts = new RiftOutboundSink(sender),
            Towers = new TowerOutboundSink(sender),
            Seasons = new SeasonOutboundSink(sender),
            Shrines = new ShrineOutboundSink(sender),
            Lightning = new LightningOutboundSink(sender),
            Commerce = new CommerceOutboundSink(sender),
            Furnaces = new FurnaceOutboundSink(sender),
            Chests = new ChestOutboundSink(sender),
            Trades = new PlayerTradeOutboundSink(sender),
            Duels = new DuelOutboundSink(sender),
            Pets = new PetOutboundSink(sender),
            GuildWars = new GuildWarOutboundSink(sender),
            WorldBoss = new WorldBossOutboundSink(sender),
            Chat = new ChatOutboundSink(sender),
            Commands = new CommandOutboundSink(sender),
            Environment = new WorldEnvironmentSink(sender),
            Codex = new CodexOutboundSink(sender),
        };
    }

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

        ServerLaunch launch = LaunchReader.Read(
            ConfigurationManager.Instance.Get<HostRuntimeOptions>(), Environment.GetEnvironmentVariable, args);
        SingleplayerSettings? singleplayer = launch.Singleplayer;

        if (singleplayer is { Secret.Length: < 16 })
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
        bool isLocalWorld = singleplayer is not null && launch.Database.Provider == Carbon.Abstractions.Persistence.DatabaseProvider.Sqlite;
        using System.IO.FileStream? worldLock = isLocalWorld
            ? await WorldLock.TryAcquireAsync(launch.Database.ConnectionString, WorldLock.OldHostWait).ConfigureAwait(false)
            : null;
        if (isLocalWorld && worldLock is null)
        {
            await Console.Error.WriteLineAsync("This world is already open in another game.").ConfigureAwait(false);
            return WorldLock.AlreadyOpenExitCode;
        }

        using PersistenceStores stores = PersistenceStoreFactory.Create(launch.Database.Provider, launch.Database.ConnectionString);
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
        Carbon.Abstractions.Persistence.WorldSettingsRecord terrain = new(launch.World.Seed, launch.World.Frequency, launch.World.TileSize);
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
            launch.Entropy.Secret,
            launch.Entropy.BootSalt,
            FixedTickClock.WorldTickRate,
            launch.Entropy.EpochSeconds).ConfigureAwait(false);

        Pbkdf2PasswordHasher hasher = new();
        SessionTransportRegistry transportRegistry = new();
        StreamSender streamSender = new(transportRegistry, loggerFactory.CreateLogger<StreamSender>());
        ILogger datagramLogger = loggerFactory.CreateLogger<DatagramSender>();
        WorldSinks sinks = CreateWorldSinks(streamSender, datagramLogger);

        // Gameplay config is server-authoritative (ADR-014): the server builds its domains from the same snapshot it
        // serves to clients, so both sides always run on identical bytes. Community mods (ADR-069) overlay cleanly on top.
        string configDir = ResolveConfigDirectory(launch.Content.ConfigDirectory);
        string? modsDir = ModDirectoryLocator.Resolve(launch.Content.ModsDirectory, configDir);
        GameConfigStore config = GameConfigStore.Load(configDir, ServerOnlyDocuments, modsDir, operatorDocuments: OperatorDocuments);
        HostModdingComposition.LogLoadedConfigAndMods(config, logger);

        ServerGameConfig gameData = ServerGameConfig.Load(config.Catalog);
        DebugContentCheck.Apply(launch.Debug, gameData.StatusEffects, gameData.Economy.ItemRules);
        CreatureContent creatureContent = gameData.Creatures;
        StructureCatalog structureCatalog = ServerGameConfig.LoadStructures(config.Catalog);
        WorldTemplateCatalog worldCatalog = WorldTemplateCatalogLoader.Load(config.Catalog);

        ChatRules chatRules = ChatRulesLoader.Load(config.Catalog);
        ChatProfanityMask nameMask = new(chatRules.MaskedWords);
        ShutdownDoors doors = new();

        // What the worlds share is made before the first of them.
        SharedWorldState shared = new(new SharedBounties(stores.Bounties, entropy, creatureContent, gameData.Economy.Items));

        // Built before the worlds, which are born with the Creative Mode policy (ADR-078).
        RoleCatalog roleCatalog = RoleCatalogLoader.Load(config.Catalog);
        RoleCommandAuthorization commandAuthorization = new(roleCatalog);
        ConnectionRoleTracker roleTracker = new(
            commandAuthorization,
            singleplayerAllowCheats: singleplayer?.AllowCheats == true,
            ownerAccountsCsv: launch.Accounts.Owners,
            privilegeSink: new TransportPrivilegeSink(transportRegistry));

        WorldDirectory world = new(worldCatalog, template => new AuthoritativeWorldDependencies
        {
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.WorldKind != Carbon.Contracts.Common.WorldKind.TownHub ? launch.World.Seed : template.WorldSeed,
            TileSize = launch.World.TileSize,
            Frequency = template.WorldKind != Carbon.Contracts.Common.WorldKind.TownHub ? launch.World.Frequency : template.Frequency,
            TickRate = FixedTickClock.WorldTickRate,
            ChunkDeltaStore = stores.ChunkDeltas,
            CharacterStore = stores.Characters,
            Sinks = sinks,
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
            Water = gameData.Water,
            Races = gameData.Races,
            PropHarvest = gameData.Harvest,
            Logger = logger,
            BuildPermissions = stores.BuildPermissions,
            NameMask = nameMask,
            ClosedArrivalGround = singleplayer is null,
            Shared = shared,
            SingleplayerMode = singleplayer is not null,
            SingleplayerDefaultGameMode = singleplayer?.GameMode ?? Carbon.Contracts.Common.GameMode.Survival,
            SingleplayerCheatsOverride = roleTracker,
            RoleTracker = roleTracker,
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
        // ADR-058: chat routes outside the world lock; the world answers Nearby lookups on its tick and feeds the roster.
        ChatEvidenceLog chatEvidence = new();
        ChatParts chat = new(
            chatRules,
            sinks.Chat,
            stores.ChatModeration,
            () => world.CurrentTick,
            logger: logger,
            fees: world,
            evidence: chatEvidence);

        // ADR-060: friends and guilds route outside the world lock too; guilds are loaded once and kept in memory, and
        // the Guild chat channel asks them for its recipients. The founding cost comes from economy.json.
        using SocialParts social = new(
            new SocialRules(),
            new SocialOutboundSink(streamSender),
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

        social.Load(
            await stores.Social.LoadGuildsAsync().ConfigureAwait(false),
            await stores.Social.LoadGuildApplicationsAsync().ConfigureAwait(false));

        await world.OpenGuildWarsAsync(social.WarRoster, stores.GuildWar).ConfigureAwait(false);

        // ADR-101: parties live in memory and span every world; the directory steps them after the worlds.
        Carbon.Application.Parties.PartyParts party = new(
            new Carbon.Application.Parties.PartyRules(),
            new PartyOutboundSink(streamSender),
            chat.Notices,
            connectionId => world.ResolveForConnection(connectionId).WorldId,
            chat.BlockLists);
        shared.JoinParties(party.Roster, party.Heartbeat);

        // ADR-086: the auction house keeps its state in the store; only its world steps run on the tick.
        Carbon.Application.Auction.AuctionService auction = new(
            stores.Auction,
            world,
            new AuctionOutboundSink(streamSender),
            () => world.DefaultWorld.AuctionTerms,
            logger);

        // ADR-108: one ledger of achievements and titles for every world, fed by the worlds, friends and guilds.
        AchievementCatalog achievementCatalog = config.Catalog.TryGet(AchievementCatalog.DocumentName, out ConfigCatalogEntry? achievementsEntry)
            ? AchievementCatalog.LoadFromJson(System.Text.Encoding.UTF8.GetString(achievementsEntry.Utf8.Span))
            : AchievementCatalog.LoadEmbedded();
        AchievementBook achievementBook = new(achievementCatalog);
        AchievementAnnouncer achievementAnnouncer = new(new AchievementOutboundSink(streamSender), chat.Notices, social.GuildChannel);
        AchievementStorage achievementStorage = new(
            achievementBook,
            achievementAnnouncer,
            achievementCatalog,
            stores.Achievements,
            new StoredAchievementHistory(stores.Codex, stores.Tower, creatureContent.Catalog),
            logger);
        AchievementLedger achievements = new(
            achievementBook, achievementStorage, achievementAnnouncer, world.DefaultWorld.Progression.StagePower.GetEquivalentStage);
        shared.Achievements.Set(achievements);
        shared.AchievementStorage.Set(achievementStorage);
        social.Achievements = achievements;

        // ADR-110: letters live in the store; only their world steps run on the tick.
        Carbon.Application.Mail.MailService mail = new(
            stores.Mail,
            world,
            new MailOutboundSink(streamSender),
            chat.Moderation,
            chatRules.MaskedWords,
            () => world.DefaultWorld.MailTerms,
            name => chat.Roster.TryFindOnlinePlayer(name, out Carbon.Abstractions.Commands.OnlinePlayerEntry found) ? found.ConnectionId : 0UL,
            logger);
        shared.SystemMail.Set(mail);

        shared.Notices.Set(chat.Notices);
        shared.BlockList.Set(chat.BlockLists);
        ChatRouter chatRouter = chat.Router(world, social.GuildChannel, party.Roster);
        shared.Presence.Set(new PlayerPresenceFanout(chat.Presence, social.Presence, achievements, party.Presence));

        HostModdingRuntime modding = HostModdingComposition.Create(config, world, chat.Notices, sinks.Commands, entropy, logger);

        ServerGameConfig.BindHotReload(config, world);
        SingleplayerAuthOptions singleplayerAuth = singleplayer is not null
            ? new SingleplayerAuthOptions(true, singleplayer.Secret)
            : SingleplayerAuthOptions.Disabled;

        // Sign-in and password change count wrong passwords together and hash behind one gate.
        LoginAttemptGate signInAttempts = new(new LoginRateLimiter(launch.Accounts.MaxRegistrationsPerAddress), TimeProvider.System);
        using PasswordHashGate hashGate = new();
        PasswordChecker passwordChecker = new(hasher, hashGate);
        KickedAccounts kicked = new(TimeProvider.System);
        AccountServices accounts = AccountServices.Create(
            stores.Accounts,
            stores.Characters,
            stores.RememberTokens,
            hasher,
            hashGate,
            passwordChecker,
            signInAttempts,
            singleplayerAuth,
            doors,
            kicked,
            TimeProvider.System,
            () => world.DefaultWorld.ItemRules,
            () => world.DefaultWorld.Progression,
            () => world.DefaultWorld.Races,
            new DebugStarterKit
            {
                ForgeKit = launch.Debug.UseForgeKit,
                PetKit = launch.Debug.UsePetKit,
                StarterItems = launch.Debug.StarterItems,
                WornGear = launch.Debug.UseWornGear,
                WornGearPercents = launch.Debug.WornGearPercents,
                ArmorFxLevel = launch.Debug.ArmorFxLevel,
                ArmorFxLines = launch.Debug.ArmorFxLines,
            },
            logger);

        if (launch.Debug.IsActive)
        {
            string applied = world.ApplyDebugOverrides(launch.Debug);
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("DEBUG world overrides active ({Overrides}); never use this host build in production.", applied);
            }
        }

        await world.InitializeAllFromStoreAsync().ConfigureAwait(false);
        HostModdingComposition.EmitWorldStarted(modding, world);

        if (launch.VerifyBoot)
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Boot verification succeeded (Provider={Provider}, Seed={Seed}, GeneratorVersion={Version}).",
                    launch.Database.Provider,
                    world.WorldSeed,
                    AuthoritativeWorld.GeneratorVersion);
            }

            return 0;
        }

        // Before anybody can connect: until the account exists, any client could register an owner's name (ADR-137).
        if (singleplayer is null)
        {
            string settingsDirectory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(ConfigurationManager.Instance.ConfigFilePath))!;
            await new OwnerAccountProvisioner(stores.Accounts, hasher, new OwnerPasswordFile(settingsDirectory), TimeProvider.System, logger)
                .ProvisionAsync(OwnerAccountList.Parse(launch.Accounts.Owners))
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
        HeartbeatFile? heartbeat = singleplayer is not null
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
            () => world.PendingSaveCount + social.Flushing.QueuedSaveCount,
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
                await social.Flushing.FlushAsync().ConfigureAwait(false);
            },
            texts,
            logger,
            operations.BackupInterval,
            TimeProvider.System);

        chatEvidence.AccountOfConnection = connectionId =>
            roleTracker.TryGetCaller(connectionId, string.Empty, out Carbon.Abstractions.Permissions.CommandCaller? caller) ? caller!.AccountId : Guid.Empty;
        (CommandDispatcher commandDispatcher, ParentProcessWatchdog parentWatchdog) = HostCommandComposition.Create(
            singleplayer,
            launch.ParentPid,
            world,
            chat,
            sinks.Commands,
            commandAuthorization,
            roleTracker,
            stores.Accounts,
            stores.RememberTokens,
            transportRegistry,
            config,
            cts,
            logger,
            modding,
            kicked,
            countdown,
            status,
            backups,
            chatEvidence);
        using ParentProcessWatchdog watchdogScope = parentWatchdog;
        HostModdingComposition.BindHotReload(config, modding, world, chat.Roster, commandDispatcher, FixedTickClock.WorldTickRate, logger);

        // Hot reload swaps the served manifest and the running domains together; watched once every step is registered.
        using ConfigHotReloadWatcher? configWatcher = launch.Content.HotReload ? new(config, logger) : null;

        PasswordChangeService passwords = new(
            stores.Accounts,
            hasher,
            passwordChecker,
            stores.RememberTokens,
            signInAttempts,
            hashGate,
            kicked,
            transportRegistry,
            TimeProvider.System,
            logger,
            singleplayerAuth);

        NetworkApplication app = Startup.Build(
            launch.Listeners,
            accounts,
            world,
            transportRegistry,
            logger,
            config,
            cts.Token,
            new ChatRequestPorts(chatRouter, chat.BlockLists, chat.Answers),
            social.Requests,
            roleTracker,
            commandDispatcher,
            chat.Roster,
            auction,
            party.Service,
            mail,
            passwords: passwords,
            commandAnswers: new CommandAnswerPort(streamSender),
            loopbackOnly: singleplayer is not null);
        await using ConfiguredAsyncDisposable appScope = app.ConfigureAwait(false);

        // Audit TS-5: a failed tick stops the network app too, and the process exits non-zero so its supervisor restarts it.
        WorldTickRunner tickRunner = new(tickLoop(world), loggerFactory.CreateLogger<WorldTickRunner>(), cts.Cancel, social.Flushing.FlushAsync, social.Flushing.FlushAllAsync)
        {
            Statistics = statistics,
        };

        ushort activeTcpPort = launch.Listeners.TcpPort ?? ConfigurationManager.Instance.Get<NetworkSocketOptions>().Port;
        NetworkWebSocketOptions wsOptions = ConfigurationManager.Instance.Get<NetworkWebSocketOptions>();
        ushort activeWsPort = !launch.Listeners.ListensOnWebSocket ? (ushort)0 : launch.Listeners.WebSocketPort ?? wsOptions.Port;
        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Carbon.Host ready (Provider={Provider}, Seed={Seed}, TickRate={TickRate}Hz, TCP={TcpPort}, UDP={UdpPort}, WS={WsPort}{WsPath}, PublicKey={PublicKey}).",
                launch.Database.Provider,
                launch.World.Seed,
                FixedTickClock.WorldTickRate,
                activeTcpPort,
                launch.Listeners.UdpPort,
                activeWsPort,
                launch.Listeners.WebSocketPath ?? wsOptions.Path,
                Convert.ToHexString(Nalix.Runtime.Handlers.HandshakeHandlers.ServerPublicKey.AsSpan()));
        }

        if (singleplayer is not null)
        {
            await Console.Out.WriteLineAsync($"CARBON_HOST_READY tcp={activeTcpPort} udp={launch.Listeners.UdpPort}").ConfigureAwait(false);
            await Console.Out.FlushAsync().ConfigureAwait(false);
        }

        if (singleplayer is null)
        {
            _ = new ServerConsoleCommandLoop(commandDispatcher, commandAuthorization, logger).StartBackground(cts.Token);
        }

        Task operationsLoop = OperationsLoop.RunAsync(countdown, status, heartbeat, backups, logger, cts.Token);
        List<ListenerPort> ports =
        [
            new(SocketType.Stream, activeTcpPort, "CARBON_TCP_PORT ([NetworkSocket] Port)"),
            new(SocketType.Dgram, launch.Listeners.UdpPort, "CARBON_UDP_PORT ([HostRuntime] UdpPort)"),
        ];
        if (activeWsPort != 0)
        {
            ports.Add(new(SocketType.Stream, activeWsPort, "CARBON_WS_PORT ([NetworkWebSocket] Port)"));
        }

        int exitCode = await HostLifetime.RunAsync(app.RunAsync, tickRunner, cts, () => BusyPortReport.Write(logger, ports)).ConfigureAwait(false);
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
