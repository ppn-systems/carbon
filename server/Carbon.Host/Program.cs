// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Identity;
using Carbon.Application.Modding;
using Carbon.Application.Permissions;
using Carbon.Application.Social;
using Carbon.Application.World;
using Carbon.Application.World.Entropy;
using Carbon.Configuration.Catalog;
using Carbon.Configuration.Modding;
using Carbon.Creatures;
using Carbon.Economy;
using Carbon.Host.Composition;
using Carbon.Host.Configuration;
using Carbon.Host.Lifecycle;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Config;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence;
using Carbon.Infrastructure.Security;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Worlds;
using Carbon.Primitives.Random;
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
    /// Config documents the server uses but never sends to clients: drop rates, price tunables and spawn rules are
    /// server decisions a client has no reason to see.
    /// </summary>
    private static readonly string[] s_serverOnlyDocuments = ["chat", "economy", "loot", "roles", "spawning", "traders"];

    /// <summary>Boots migrations, initializes the authoritative world, and runs listeners until shutdown.</summary>
    public static async Task<int> Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        // Ensure Nalix.Hosting's module initializer runs first so ConfigurationManager points to server.ini (not default.ini).
        _ = NetworkApplication.CreateBuilder();
        Startup.SeedDefaultNetworkOptions(ConfigurationManager.Instance);

        HostRuntimeOptions options = ConfigurationManager.Instance.Get<HostRuntimeOptions>()
                                                                  .WithEnvironmentOverrides(Environment
                                                                  .GetEnvironmentVariable);
        options.ApplyCommandLineArgs(args);

        if (options.Singleplayer && (string.IsNullOrWhiteSpace(options.SingleplayerSecret) || options.SingleplayerSecret.Length < 16))
        {
            await Console.Error.WriteLineAsync("Singleplayer mode requires CARBON_SINGLEPLAYER_SECRET (at least 16 characters).").ConfigureAwait(false);
            return 2;
        }

        using ILoggerFactory loggerFactory = LoggerFactory.Create(b =>
            b.SetMinimumLevel(LogLevel.Information).AddConsole());

        ILogger logger = loggerFactory.CreateLogger("Carbon.Host");

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Loaded server configuration from {Path}.", ConfigurationManager.Instance.ConfigFilePath);
        }

        using PersistenceStores stores = PersistenceStoreFactory.Create(options.Provider, options.ConnectionString);
        await stores.Migrator.MigrateAsync().ConfigureAwait(false);

        // ADR-026: gameplay rolls use a server-only secret (persisted per world, or injected for tests and replays),
        // never the public world seed. The secret is never logged.
        GameplayEntropy entropy = await GameplayEntropy.LoadAsync(
            stores.GameplaySecrets,
            options.GameplaySecret,
            options.GameplayBootSalt,
            options.TickRate,
            options.GameplayEpochSeconds).ConfigureAwait(false);

        Pbkdf2PasswordHasher hasher = new();
        SessionTransportRegistry transportRegistry = new();
        WorldOutboundSink outboundSink = new(transportRegistry, loggerFactory.CreateLogger<WorldOutboundSink>());

        // Gameplay config is server-authoritative (ADR-014): the server builds its domains from the same snapshot it
        // serves to clients, so both sides always run on identical bytes. Community mods (ADR-069) overlay cleanly on top.
        string configDir = ResolveConfigDirectory(options.ConfigDirectory);
        string? modsDir = ResolveModsDirectory(options.ModsDirectory, configDir);
        GameConfigStore config = GameConfigStore.Load(configDir, s_serverOnlyDocuments, modsDir);

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Loaded {Count} config documents from {Directory} (manifest v{Version}, mods={ModCount}).",
                config.Entries.Count,
                config.Directory,
                config.ManifestVersion,
                config.LoadedMods.Count);
            for (int i = 0; i < config.LoadedMods.Count; i++)
            {
                ModManifest mod = config.LoadedMods[i].Manifest;
                logger.LogInformation("  + Mod loaded: {ModId} v{Version} ({Name})", mod.Id, mod.Version, mod.Name);
            }
        }

        ServerGameConfig gameData = ServerGameConfig.Load(config.Catalog);
        CreatureContent creatureContent = ServerGameConfig.LoadCreatures(config.Catalog);
        StructureCatalog structureCatalog = ServerGameConfig.LoadStructures(config.Catalog);
        WorldTemplateCatalog worldCatalog = config.Catalog.TryGet("worlds", out ConfigCatalogEntry? worldsEntry)
            ? WorldTemplateCatalog.LoadFromJson(worldsEntry.Utf8.Span)
            : WorldTemplateCatalog.LoadFromFileOrEmbedded(System.IO.Path.Combine(config.Directory, "worlds.json"));
        ModScriptRuntime modScripts = ModScriptRuntime.LoadFromMods(config.LoadedMods);

        WorldDirectory world = new(worldCatalog, template => new AuthoritativeWorldDependencies
        {
            WorldId = template.WorldId,
            WorldKind = template.WorldKind,
            GeneratorKind = template.GeneratorKind,
            WorldSeed = template.WorldId == "overworld" ? options.WorldSeed : template.WorldSeed,
            TileSize = options.TileSize,
            Frequency = template.WorldId == "overworld" ? options.Frequency : template.Frequency,
            TickRate = options.TickRate,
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
            Skills = gameData.Skills,
            Npcs = gameData.Npcs,
        });
        foreach (AuthoritativeWorld instance in world.Worlds)
        {
            instance.LoadBuildPermissions(await stores.BuildPermissions.LoadAllAsync().ConfigureAwait(false));
        }

        // ADR-058: chat routes outside the world lock; the world answers Nearby lookups on its tick and feeds the roster.
        ChatRules chatRules = ChatRules.LoadFromFileOrDefault(System.IO.Path
                                       .Combine(config.Directory, "chat.json"));

        ChatService chat = new(
            chatRules,
            outboundSink,
            world,
            stores.ChatModeration,
            () => world.CurrentTick,
            logger: logger,
            fees: world);

        // ADR-060: friends and guilds route outside the world lock too; guilds are loaded once and kept in memory, and
        // the Guild chat channel asks them for its recipients. The founding cost comes from economy.json.
        using SocialService social = new(
            new SocialRules(),
            outboundSink,
            chat,
            new ChatProfanityMask(chatRules.MaskedWords),
            stores.Social,
            () => world.DefaultWorld.GuildCreateGold,
            blocks: chat,
            gold: world,
            logger: logger);

        social.LoadGuilds(await stores.Social.LoadGuildsAsync().ConfigureAwait(false));
        social.LoadGuildApplications(await stores.Social.LoadGuildApplicationsAsync().ConfigureAwait(false));

        world.Notices = chat;
        chat.GuildChannel = social;
        world.Presence = new PlayerPresenceFanout(chat, social);
        world.ApplyGameData(gameData.Economy, gameData.Needs, gameData.Food, gameData.Progression, gameData.StatusEffects, gameData.Stamina, gameData.Water, gameData.Props, gameData.Races, gameData.Harvest, gameData.Skills);

        WorldModScriptBridge? modScriptBridge = null;
        if (config.LoadedMods.Count > 0 || modScripts.RuleCount > 0)
        {
            modScriptBridge = new WorldModScriptBridge(world, chat, outboundSink, () => world.CurrentTick, logger);
            if (modScripts.RuleCount > 0)
            {
                world.OnModScriptEvent = (kind, data) =>
                {
                    ulong seed = world.CurrentTick ^ world.WorldSeed ^ data.PlayerConnectionId;
                    DeterministicRandom rng = new(seed == 0UL ? 1UL : seed);
                    _ = modScripts.ExecuteEvent(kind, in data, modScriptBridge, ref rng);
                };
            }
        }

        ServerGameConfig.BindHotReload(config, world);
        SingleplayerAuthOptions singleplayerAuth = options.Singleplayer
            ? new SingleplayerAuthOptions(true, options.SingleplayerSecret)
            : SingleplayerAuthOptions.Disabled;

        RoleCatalog roleCatalog = FileRoleCatalogLoader.LoadFromFileOrDefault(System.IO.Path.Combine(config.Directory, "roles.json"));
        RoleCommandAuthorization commandAuthorization = new(roleCatalog);
        ConnectionRoleTracker roleTracker = new(
            commandAuthorization,
            singleplayerAllowCheats: options.Singleplayer && options.SingleplayerAllowCheats,
            ownerAccountsCsv: options.OwnerAccounts,
            privilegeSink: new TransportPrivilegeSink(transportRegistry));

        using AuthService authService = new(
            stores.Accounts,
            stores.Characters,
            hasher, time: null,
            () => world.DefaultWorld.ItemRules,
            () => world.DefaultWorld.Progression,
            stores.RememberTokens,
            () => world.DefaultWorld.Races, singleplayerAuth)
        {
            DebugKit = new DebugStarterKit
            {
                ForgeKit = options.DebugOverrides.UseForgeKit,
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
        if (modScripts.RuleCount > 0 && modScriptBridge is not null)
        {
            foreach (AuthoritativeWorld instance in world.Worlds)
            {
                DeterministicRandom rng = new(world.WorldSeed == 0UL ? 1UL : world.WorldSeed);
                _ = modScripts.ExecuteEvent(
                    ModScriptEventKind.OnWorldStart,
                    new ModScriptEventData(instance.WorldId, IsNight: false, IsBloodMoon: false),
                    modScriptBridge,
                    ref rng);
            }
        }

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

        using CancellationTokenSource cts = new();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        // Hot reload swaps the served manifest and the running domains together (ServerGameConfig.BindHotReload).
        using ConfigHotReloadWatcher? configWatcher = options.ConfigHotReload ? new(config, logger) : null;
        string rolesConfigPath = System.IO.Path.Combine(config.Directory, "roles.json");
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
            rolesConfigPath,
            cts,
            logger,
            modScripts,
            modScriptBridge);
        using ParentProcessWatchdog watchdogScope = parentWatchdog;

        NetworkApplication app = Startup.Build(
            options,
            authService,
            world,
            transportRegistry,
            logger,
            config,
            cts.Token,
            chat,
            social,
            roleTracker,
            commandDispatcher,
            chat);
        await using ConfiguredAsyncDisposable appScope = app.ConfigureAwait(false);

        // Audit TS-5: a failed tick stops the network app too, and the process exits non-zero so its supervisor restarts it.
        WorldTickHostedRunner tickRunner = new(world, loggerFactory.CreateLogger<WorldTickHostedRunner>(), cts.Cancel);

        ushort activeTcpPort = options.TcpPort ?? ConfigurationManager.Instance.Get<NetworkSocketOptions>().Port;
        if (logger.IsEnabled(LogLevel.Information))
        {
            NetworkWebSocketOptions wsOptions = ConfigurationManager.Instance.Get<NetworkWebSocketOptions>();

            logger.LogInformation(
                "Carbon.Host ready (Provider={Provider}, Seed={Seed}, TickRate={TickRate}Hz, TCP={TcpPort}, UDP={UdpPort}, WS={WsPort}{WsPath}, PublicKey={PublicKey}).",
                options.Provider,
                options.WorldSeed,
                options.TickRate,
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

    private static string? ResolveModsDirectory(string configured, string configDirectory)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return System.IO.Path.GetFullPath(configured.Trim());
        }

        string baseMods = System.IO.Path.Combine(AppContext.BaseDirectory, "mods");
        if (System.IO.Directory.Exists(baseMods))
        {
            return baseMods;
        }

        string cwdMods = System.IO.Path.Combine(Environment.CurrentDirectory, "mods");
        if (System.IO.Directory.Exists(cwdMods))
        {
            return cwdMods;
        }

        string? resourcesParent = System.IO.Directory.GetParent(configDirectory)?.Parent?.FullName;
        if (!string.IsNullOrWhiteSpace(resourcesParent))
        {
            string besideRepoMods = System.IO.Path.Combine(resourcesParent, "mods");
            if (System.IO.Directory.Exists(besideRepoMods))
            {
                return besideRepoMods;
            }
        }

        return null;
    }
}
