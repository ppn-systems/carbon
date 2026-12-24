// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Abstractions.Configuration;
using Carbon.Primitives.Random;
using Nalix.Abstractions;
using Nalix.Environment.Configuration.Binding;
using Carbon.Abstractions.Persistence;

namespace Carbon.Infrastructure.Configuration;

/// <summary>
/// Runtime configuration bound from Nalix <c>default.ini</c> (<c>[HostRuntime]</c>) and <c>CARBON_*</c> environment
/// variable overrides for Native AOT hosting with zero reflection binders.
/// </summary>
[IniComment("Carbon dedicated game server runtime configuration.")]
public sealed partial class HostRuntimeOptions : ConfigurationLoader
{
    /// <summary>Default local SQLite connection string for dev and tests.</summary>
    public const string DefaultSqliteConnectionString = "Data Source=carbon_world.db";

    /// <summary>Default gameplay key rotation period: ten minutes.</summary>
    public const int DefaultGameplayEpochSeconds = 600;

    /// <summary>Default registrations allowed per client address in ten minutes.</summary>
    public const int DefaultMaxRegistrationsPerAddress = 5;

    /// <summary>Gets or sets the active database provider.</summary>
    [IniComment("Active persistence provider: Sqlite or Postgres.")]
    public DatabaseProvider Provider { get; set; } = DatabaseProvider.Sqlite;

    /// <summary>Gets or sets the provider connection string.</summary>
    [IniComment("Database connection string (for Postgres in production, prefer CARBON_DB_CONNECTION).")]
    public string ConnectionString { get; set; } = DefaultSqliteConnectionString;

    /// <summary>
    /// Gets or sets the deterministic world generation seed. Public: clients receive it to mirror terrain, so it must
    /// never drive a gameplay roll (those use the gameplay secret, ADR-026).
    /// </summary>
    [IniComment("Deterministic public world generation seed.")]
    public ulong WorldSeed { get; set; } = 1337UL;

    /// <summary>Gets or sets the physical tile size in world units.</summary>
    [IniComment("Physical tile size in world units.")]
    public float TileSize { get; set; } = 32f;

    /// <summary>Gets or sets the macro terrain frequency.</summary>
    [IniComment("Macro terrain noise frequency.")]
    public float Frequency { get; set; } = 0.0008f;

    /// <summary>Gets or sets the fixed simulation tick rate in Hertz.</summary>
    [IniComment("Fixed authoritative simulation tick rate in Hz.")]
    public ushort TickRate { get; set; } = 30;

    /// <summary>Gets or sets the authenticated UDP (NDP) listen port.</summary>
    [IniComment("Authenticated UDP (NDP) listen port (1-65535).")]
    public ushort UdpPort { get; set; } = 57208;

    /// <summary>Gets or sets whether the WebSocket listener is enabled (port/host/path come from [NetworkWebSocket]).</summary>
    [IniComment("Enable WebSocket listener (configured in [NetworkWebSocket]).")]
    public bool EnableWebSocket { get; set; } = true;

    /// <summary>
    /// Gets or sets the gameplay config directory (<c>resources/config</c>, ADR-014).
    /// Empty means "locate <c>resources/config</c> above the working or base directory".
    /// </summary>
    [IniComment("Gameplay config directory (empty locates resources/config automatically).")]
    public string ConfigDirectory { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the community mod packs directory (<c>mods/</c>, ADR-069).
    /// Empty checks for a local <c>mods</c> folder next to executables, working directory, or <c>resources/</c>.
    /// </summary>
    [IniComment("Community mod packs directory (empty auto-detects mods/ if present).")]
    public string ModsDirectory { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether config file edits are hot-reloaded: the running server domains and the
    /// manifest pushed to clients switch together. On by default; <c>CARBON_CONFIG_HOT_RELOAD=0</c> turns it off.
    /// </summary>
    [IniComment("Watch gameplay config files for hot-reload changes.")]
    public bool ConfigHotReload { get; set; } = true;

    /// <summary>Gets or sets the gameplay key rotation period in seconds of server time (<c>CARBON_GAMEPLAY_EPOCH_SECONDS</c>).</summary>
    [IniComment("Gameplay entropy key rotation epoch in seconds.")]
    public int GameplayEpochSeconds { get; set; } = DefaultGameplayEpochSeconds;

    /// <summary>Gets or sets an optional TCP listen port override (defaults to <c>[NetworkSocket] Port</c>).</summary>
    [ConfiguredIgnore("Owned by [NetworkSocket] Port in default.ini or CARBON_TCP_PORT.")]
    public ushort? TcpPort { get; set; }

    /// <summary>Gets or sets an optional WebSocket listen host override (defaults to <c>[NetworkWebSocket] Host</c>).</summary>
    [ConfiguredIgnore("Owned by [NetworkWebSocket] Host in default.ini or CARBON_WS_HOST.")]
    public string? WebSocketHost { get; set; }

    /// <summary>Gets or sets an optional WebSocket listen port override (<c>0</c> disables WebSocket; defaults to <c>[NetworkWebSocket] Port</c>).</summary>
    [ConfiguredIgnore("Owned by [NetworkWebSocket] Port in default.ini or CARBON_WS_PORT.")]
    public ushort? WebSocketPort { get; set; }

    /// <summary>Gets or sets an optional WebSocket endpoint path override (defaults to <c>[NetworkWebSocket] Path</c>).</summary>
    [ConfiguredIgnore("Owned by [NetworkWebSocket] Path in default.ini or CARBON_WS_PATH.")]
    public string? WebSocketPath { get; set; }

    /// <summary>
    /// Gets or sets the injected gameplay secret (<c>CARBON_GAMEPLAY_SECRET</c>, 32 hex characters), for tests and replays.
    /// <see langword="null"/> (the default) means the secret persisted in the database, generated on the first boot.
    /// </summary>
    [ConfiguredIgnore("ADR-026 secret must never be persisted in INI.")]
    public GameplayKey? GameplaySecret { get; set; }

    /// <summary>
    /// Gets or sets the injected per-boot salt (<c>CARBON_GAMEPLAY_BOOT_SALT</c>, up to 16 hex characters), for replays.
    /// <see langword="null"/> (the default) means a fresh random salt on every start.
    /// </summary>
    [ConfiguredIgnore("ADR-026 per-boot salt must never be persisted in INI.")]
    public ulong? GameplayBootSalt { get; set; }

    /// <summary>
    /// Gets or sets the developer-only world overrides (debug spawn tile or biome, start hour). Always empty in
    /// Release builds of the host: the <c>CARBON_DEBUG_*</c> variables are only read by Debug builds.
    /// </summary>
    [ConfiguredIgnore("Developer-only debug overrides are read from CARBON_DEBUG_* environment variables.")]
    public WorldDebugOverrides DebugOverrides { get; set; } = new();

    /// <summary>
    /// Gets or sets whether the host runs as an integrated local singleplayer sidecar (ADR-064): enforces loopback-only
    /// authentication using <see cref="SingleplayerSecret"/>, disables WebSockets, and watches <see cref="ParentPid"/>.
    /// </summary>
    [ConfiguredIgnore("Singleplayer sidecar mode must be supplied at launch.")]
    public bool Singleplayer { get; set; }

    /// <summary>
    /// Gets or sets the default game mode configured for the active singleplayer world (<c>CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE</c>, ADR-078).
    /// </summary>
    [ConfiguredIgnore("Owned by singleplayer world.ini and CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE.")]
    public Carbon.Contracts.Common.GameMode SingleplayerDefaultGameMode { get; set; } = Carbon.Contracts.Common.GameMode.Survival;

    /// <summary>
    /// Gets or sets the per-launch secret (<c>CARBON_SINGLEPLAYER_SECRET</c>) authenticating the local singleplayer client (ADR-064).
    /// Never persisted on disk.
    /// </summary>
    [ConfiguredIgnore("ADR-064 singleplayer secret must never be persisted in INI.")]
    public string? SingleplayerSecret { get; set; }

    /// <summary>
    /// Gets or sets the parent desktop client process ID (<c>--parent-pid</c> / <c>CARBON_PARENT_PID</c>) monitored by the watchdog (ADR-064).
    /// </summary>
    [ConfiguredIgnore("Parent PID is supplied per launch.")]
    public int? ParentPid { get; set; }

    /// <summary>
    /// Gets or sets the comma/semicolon-delimited usernames automatically elevated to the <c>owner</c> role on sign-in
    /// (<c>CARBON_OWNER_ACCOUNTS</c>, ADR-065).
    /// </summary>
    public string OwnerAccounts { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets how many accounts one client address may register in ten minutes (0 sets no limit). Every player
    /// behind one NAT or local proxy shares the address.
    /// </summary>
    [IniComment("Accounts one client address may register in 10 minutes; 0 = no limit.")]
    public int MaxRegistrationsPerAddress { get; set; } = DefaultMaxRegistrationsPerAddress;

    /// <summary>
    /// Gets or sets whether the singleplayer loopback user receives the configured <c>singleplayerCheatsRole</c>
    /// (<c>CARBON_SINGLEPLAYER_ALLOW_CHEATS=1</c> or <c>--allow-cheats</c>, ADR-065). Never persisted on disk and ignored
    /// unless <see cref="Singleplayer"/> is <see langword="true"/>.
    /// </summary>
    [ConfiguredIgnore("Singleplayer cheat toggle is supplied per launch by the client.")]
    public bool SingleplayerAllowCheats { get; set; }

    /// <summary>
    /// Binds a new <see cref="HostRuntimeOptions"/> from the <c>[HostRuntime]</c> section of <paramref name="config"/>
    /// and optionally overlays <c>CARBON_*</c> environment variables.
    /// </summary>
    /// <param name="config">Loaded Nalix INI configuration file.</param>
    /// <param name="readEnv">Optional environment variable reader for <c>CARBON_*</c> overrides.</param>
    /// <returns>The validated runtime options.</returns>
    /// <exception cref="InvalidOperationException">Postgres is selected without a connection string, or a value is out of range.</exception>
    internal static HostRuntimeOptions FromIni(IniConfig config, Func<string, string?>? readEnv = null)
    {
        ArgumentNullException.ThrowIfNull(config);

        HostRuntimeOptions options = new();
        options.BindProperties(config, "HostRuntime");

        if (readEnv is not null)
        {
            return options.WithEnvironmentOverrides(readEnv);
        }

        ValidateAndNormalize(options);
        return options;
    }

    /// <summary>Loads options from <paramref name="readEnv"/> (environment variable reader) with safe local SQLite defaults.</summary>
    /// <param name="readEnv">Environment variable reader.</param>
    /// <returns>The options.</returns>
    /// <exception cref="InvalidOperationException">Postgres is selected without a connection string, or a variable is malformed.</exception>
    internal static HostRuntimeOptions FromEnvironment(Func<string, string?> readEnv)
    {
        ArgumentNullException.ThrowIfNull(readEnv);
        return new HostRuntimeOptions().WithEnvironmentOverrides(readEnv);
    }

    /// <summary>
    /// Returns a copy of these options with any non-empty <c>CARBON_*</c> environment variables applied on top,
    /// leaving cached INI instances untouched.
    /// </summary>
    /// <param name="readEnv">Environment variable reader.</param>
    /// <returns>A validated copy with environment overrides applied.</returns>
    /// <exception cref="InvalidOperationException">Postgres is selected without a connection string, or a variable is malformed.</exception>
    public HostRuntimeOptions WithEnvironmentOverrides(Func<string, string?> readEnv)
    {
        ArgumentNullException.ThrowIfNull(readEnv);

        HostRuntimeOptions copy = this.CloneAllProperties();

        if (readEnv("CARBON_DB_PROVIDER") is { Length: > 0 } rawProvider && !string.IsNullOrWhiteSpace(rawProvider))
        {
            string normalizedProvider = rawProvider.Trim();
            if (string.Equals(normalizedProvider, "postgres", StringComparison.OrdinalIgnoreCase))
            {
                copy.Provider = DatabaseProvider.Postgres;
            }
            else if (string.Equals(normalizedProvider, "sqlite", StringComparison.OrdinalIgnoreCase))
            {
                copy.Provider = DatabaseProvider.Sqlite;
            }
            else
            {
                throw new InvalidOperationException("CARBON_DB_PROVIDER must be 'sqlite' or 'postgres'.");
            }
        }

        if (readEnv("CARBON_DB_CONNECTION") is { Length: > 0 } conn && !string.IsNullOrWhiteSpace(conn))
        {
            copy.ConnectionString = conn;
        }

        // ADR-128: a variable that is set and unreadable stops the start; a default in its place could move the terrain.
        if (ReadNumber(readEnv, "CARBON_WORLD_SEED", 0UL, ulong.MaxValue) is { } seed)
        {
            copy.WorldSeed = seed;
        }

        if (ReadNumber(readEnv, "CARBON_TICK_RATE", 1UL, ushort.MaxValue) is { } tickRate)
        {
            copy.TickRate = (ushort)tickRate;
        }

        if (ReadNumber(readEnv, "CARBON_TCP_PORT", 1UL, ushort.MaxValue) is { } tcpPort)
        {
            copy.TcpPort = (ushort)tcpPort;
        }

        if (ReadNumber(readEnv, "CARBON_UDP_PORT", 1UL, ushort.MaxValue) is { } udpPort)
        {
            copy.UdpPort = (ushort)udpPort;
        }

        if (readEnv("CARBON_WS_HOST") is { Length: > 0 } wsHost && !string.IsNullOrWhiteSpace(wsHost))
        {
            copy.WebSocketHost = wsHost.Trim();
        }

        if (ReadNumber(readEnv, "CARBON_WS_PORT", 0UL, ushort.MaxValue) is { } wsPort)
        {
            copy.WebSocketPort = (ushort)wsPort;
            copy.EnableWebSocket = wsPort > 0;
        }

        if (readEnv("CARBON_WS_PATH") is { Length: > 0 } wsPath)
        {
            copy.WebSocketPath = wsPath;
        }

        if (readEnv("CARBON_CONFIG_DIR") is { Length: > 0 } configDir)
        {
            copy.ConfigDirectory = configDir.Trim();
        }

        if (readEnv("CARBON_MODS_DIR") is { Length: > 0 } modsDir)
        {
            copy.ModsDirectory = modsDir.Trim();
        }

        if (readEnv("CARBON_CONFIG_HOT_RELOAD") is { Length: > 0 } hotReload)
        {
            copy.ConfigHotReload = !string.Equals(hotReload, "0", StringComparison.Ordinal);
        }

        (GameplayKey? gameplaySecret, ulong? gameplayBootSalt, int gameplayEpochSeconds) = ReadGameplayEntropy(readEnv);
        if (gameplaySecret.HasValue)
        {
            copy.GameplaySecret = gameplaySecret;
        }

        if (gameplayBootSalt.HasValue)
        {
            copy.GameplayBootSalt = gameplayBootSalt;
        }

        if (!string.IsNullOrWhiteSpace(readEnv("CARBON_GAMEPLAY_EPOCH_SECONDS")))
        {
            copy.GameplayEpochSeconds = gameplayEpochSeconds;
        }

        WorldDebugOverrides debugOverrides = ReadDebugOverrides(readEnv);
        if (debugOverrides.IsActive)
        {
            copy.DebugOverrides = debugOverrides;
        }

        if (string.Equals(readEnv("CARBON_SINGLEPLAYER")?.Trim(), "1", StringComparison.Ordinal))
        {
            copy.Singleplayer = true;
        }

        if (readEnv("CARBON_SINGLEPLAYER_SECRET") is { Length: > 0 } singleplayerSecret && !string.IsNullOrWhiteSpace(singleplayerSecret))
        {
            copy.SingleplayerSecret = singleplayerSecret.Trim();
        }

        if (ReadNumber(readEnv, "CARBON_PARENT_PID", 1UL, int.MaxValue) is { } parentPid)
        {
            copy.ParentPid = (int)parentPid;
        }

        if (int.TryParse(readEnv("CARBON_MAX_REGISTRATIONS_PER_ADDRESS"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int registrations))
        {
            copy.MaxRegistrationsPerAddress = registrations;
        }

        if (readEnv("CARBON_OWNER_ACCOUNTS") is { Length: > 0 } ownerAccounts && !string.IsNullOrWhiteSpace(ownerAccounts))
        {
            copy.OwnerAccounts = ownerAccounts.Trim();
        }

        string? rawAllowCheats = readEnv("CARBON_SINGLEPLAYER_ALLOW_CHEATS")?.Trim();
        if (string.Equals(rawAllowCheats, "1", StringComparison.Ordinal) ||
            string.Equals(rawAllowCheats, "true", StringComparison.OrdinalIgnoreCase))
        {
            copy.SingleplayerAllowCheats = true;
        }
        else if (string.Equals(rawAllowCheats, "0", StringComparison.Ordinal) ||
                 string.Equals(rawAllowCheats, "false", StringComparison.OrdinalIgnoreCase))
        {
            copy.SingleplayerAllowCheats = false;
        }

        string? rawDefaultGameMode = readEnv("CARBON_SINGLEPLAYER_DEFAULT_GAMEMODE")?.Trim();
        if (string.Equals(rawDefaultGameMode, "creative", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(rawDefaultGameMode, "1", StringComparison.Ordinal))
        {
            copy.SingleplayerDefaultGameMode = Carbon.Contracts.Common.GameMode.Creative;
        }
        else if (string.Equals(rawDefaultGameMode, "survival", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(rawDefaultGameMode, "0", StringComparison.Ordinal))
        {
            copy.SingleplayerDefaultGameMode = Carbon.Contracts.Common.GameMode.Survival;
        }

        if (copy.Singleplayer)
        {
            ApplySingleplayerConstraints(copy);
        }
        else
        {
            copy.SingleplayerAllowCheats = false;
            copy.SingleplayerDefaultGameMode = Carbon.Contracts.Common.GameMode.Survival;
        }

        ValidateAndNormalize(copy);
        return copy;
    }

    /// <summary>
    /// Applies sidecar launch flags (<c>--singleplayer</c>, <c>--parent-pid</c>) on top of loaded options.
    /// </summary>
    /// <param name="args">Command-line arguments passed to <c>Carbon.Host</c>.</param>
    public void ApplyCommandLineArgs(string[] args)
    {
        HostCommandLineParser.Apply(this, args);

        if (this.Singleplayer)
        {
            ApplySingleplayerConstraints(this);
        }
        else
        {
            this.SingleplayerAllowCheats = false;
            this.SingleplayerDefaultGameMode = Carbon.Contracts.Common.GameMode.Survival;
        }

        ValidateAndNormalize(this);
    }

    private static void ApplySingleplayerConstraints(HostRuntimeOptions target)
    {
        target.EnableWebSocket = false;
        target.WebSocketPort = 0;
        target.ConfigHotReload = false;
    }

    /// <summary>
    /// Parses <c>CARBON_GAMEPLAY_SECRET</c>, <c>CARBON_GAMEPLAY_BOOT_SALT</c> and <c>CARBON_GAMEPLAY_EPOCH_SECONDS</c>
    /// (ADR-026). A malformed secret or salt fails the boot instead of silently falling back; error messages never echo
    /// the value.
    /// </summary>
    /// <param name="readEnv">Environment variable reader.</param>
    /// <returns>The injected secret and salt (or <see langword="null"/>) and the rotation period.</returns>
    /// <exception cref="InvalidOperationException">Thrown when a variable is set but malformed.</exception>
    public static (GameplayKey? Secret, ulong? BootSalt, int EpochSeconds) ReadGameplayEntropy(Func<string, string?> readEnv)
    {
        ArgumentNullException.ThrowIfNull(readEnv);
        GameplayKey? secret = null;
        if (readEnv("CARBON_GAMEPLAY_SECRET") is { Length: > 0 } rawSecret)
        {
            string hex = rawSecret.Trim();
            Span<byte> bytes = stackalloc byte[GameplayKey.SizeInBytes];
            if (hex.Length != GameplayKey.SizeInBytes * 2
                || Convert.FromHexString(hex, bytes, out _, out int written) != System.Buffers.OperationStatus.Done
                || written != GameplayKey.SizeInBytes
                || bytes.IndexOfAnyExcept((byte)0) < 0)
            {
                throw new InvalidOperationException(
                    $"CARBON_GAMEPLAY_SECRET must be {GameplayKey.SizeInBytes * 2} hex characters (128 bits) and not all zero.");
            }

            secret = GameplayKey.FromBytes(bytes);
            bytes.Clear();
        }

        ulong? salt = null;
        if (readEnv("CARBON_GAMEPLAY_BOOT_SALT") is { Length: > 0 } rawSalt)
        {
            salt = ulong.TryParse(rawSalt.Trim(), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ulong parsed)
                ? parsed
                : throw new InvalidOperationException("CARBON_GAMEPLAY_BOOT_SALT must be up to 16 hex characters.");
        }

        int epochSeconds = (int)(ReadNumber(readEnv, "CARBON_GAMEPLAY_EPOCH_SECONDS", 1UL, int.MaxValue) ?? DefaultGameplayEpochSeconds);
        return (secret, salt, epochSeconds);
    }

    /// <summary>Reads a whole number; <see langword="null"/> when the variable is unset or blank.</summary>
    /// <exception cref="InvalidOperationException">It holds something else, or a number out of range.</exception>
    private static ulong? ReadNumber(Func<string, string?> readEnv, string name, ulong min, ulong max)
    {
        string? raw = readEnv(name);
        return string.IsNullOrWhiteSpace(raw)
            ? null
            : ulong.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong value) && value >= min && value <= max
                ? value
                : throw new InvalidOperationException(
                    string.Create(CultureInfo.InvariantCulture, $"{name} must be a whole number from {min} to {max}, not '{raw}'."));
    }

    /// <summary>
    /// Parses the developer-only <c>CARBON_DEBUG_SPAWN_TILE</c> (<c>x,y</c>), <c>CARBON_DEBUG_SPAWN_BIOME</c>
    /// (biome name), <c>CARBON_DEBUG_SPAWN_POI</c> (point of interest type), <c>CARBON_DEBUG_SPAWN_WORLD</c> (world id), <c>CARBON_DEBUG_SPAWN_OFFSET</c> (<c>dx,dy</c> tiles),
    /// <c>CARBON_DEBUG_START_HOUR</c> and <c>CARBON_DEBUG_START_LEVEL</c> variables. Release builds ignore them and always return
    /// no overrides.
    /// </summary>
    /// <param name="readEnv">Environment variable reader.</param>
    /// <returns>The overrides (empty when none are set, and always empty in Release builds).</returns>
    public static WorldDebugOverrides ReadDebugOverrides(Func<string, string?> readEnv)
    {
        ArgumentNullException.ThrowIfNull(readEnv);
#if DEBUG
        float? startHour = float.TryParse(readEnv("CARBON_DEBUG_START_HOUR"), NumberStyles.Float, CultureInfo.InvariantCulture, out float h) &&
            h >= 0f && h < 24f
            ? h
            : null;

        (byte armorFxLevel, byte armorFxLines) = ParseArmorFx(readEnv("CARBON_DEBUG_ARMOR_FX"));
        return new WorldDebugOverrides
        {
            SpawnTile = TryParsePair(readEnv("CARBON_DEBUG_SPAWN_TILE")),
            SpawnBiome = readEnv("CARBON_DEBUG_SPAWN_BIOME") is { Length: > 0 } biome ? biome.Trim() : null,
            SpawnPoi = readEnv("CARBON_DEBUG_SPAWN_POI") is { Length: > 0 } poi ? poi.Trim() : null,
            SpawnWorld = readEnv("CARBON_DEBUG_SPAWN_WORLD") is { Length: > 0 } spawnWorld ? spawnWorld.Trim() : null,
            SpawnOffset = TryParsePair(readEnv("CARBON_DEBUG_SPAWN_OFFSET")) ?? default,
            StartHour = startHour,
            StartLevel = ushort.TryParse(readEnv("CARBON_DEBUG_START_LEVEL"), NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort lv) && lv > 1
                ? lv
                : null,
            UseForgeKit = string.Equals(readEnv("CARBON_DEBUG_FORGE_KIT"), "1", StringComparison.Ordinal),
            UsePetKit = string.Equals(readEnv("CARBON_DEBUG_PETS"), "1", StringComparison.Ordinal),
            StarterItems = ParseStarterItems(readEnv("CARBON_DEBUG_STARTER_ITEMS")),
            UseWornGear = string.Equals(readEnv("CARBON_DEBUG_WORN_GEAR"), "1", StringComparison.Ordinal),
            WornGearPercents = ParseWornGearPercents(readEnv("CARBON_DEBUG_WORN_GEAR")),
            ArmorFxLevel = armorFxLevel,
            ArmorFxLines = armorFxLines,
            StatusEffects = readEnv("CARBON_DEBUG_STATUS_EFFECTS")?.Trim() ?? string.Empty,
            UseTreeStages = string.Equals(readEnv("CARBON_DEBUG_TREE_STAGES"), "1", StringComparison.Ordinal),
            UsePlantedGrove = string.Equals(readEnv("CARBON_DEBUG_PLANTED_GROVE"), "1", StringComparison.Ordinal),
            UseFarmField = string.Equals(readEnv("CARBON_DEBUG_FARM"), "1", StringComparison.Ordinal),
            UseFurnace = string.Equals(readEnv("CARBON_DEBUG_FURNACE"), "1", StringComparison.Ordinal),
            Season = readEnv("CARBON_DEBUG_SEASON")?.Trim() ?? string.Empty,
            RiftClearRooms = byte.TryParse(readEnv("CARBON_DEBUG_RIFT_CLEAR"), NumberStyles.Integer, CultureInfo.InvariantCulture, out byte cleared) ? cleared : (byte)0,
        };
#else
        return new WorldDebugOverrides();
#endif
    }

    private HostRuntimeOptions CloneAllProperties() =>
        new()
        {
            Provider = this.Provider,
            ConnectionString = this.ConnectionString,
            WorldSeed = this.WorldSeed,
            TileSize = this.TileSize,
            Frequency = this.Frequency,
            TickRate = this.TickRate,
            UdpPort = this.UdpPort,
            EnableWebSocket = this.EnableWebSocket,
            ConfigDirectory = this.ConfigDirectory,
            ModsDirectory = this.ModsDirectory,
            ConfigHotReload = this.ConfigHotReload,
            GameplayEpochSeconds = this.GameplayEpochSeconds,
            TcpPort = this.TcpPort,
            WebSocketHost = this.WebSocketHost,
            WebSocketPort = this.WebSocketPort,
            WebSocketPath = this.WebSocketPath,
            GameplaySecret = this.GameplaySecret,
            GameplayBootSalt = this.GameplayBootSalt,
            DebugOverrides = this.DebugOverrides,
            Singleplayer = this.Singleplayer,
            SingleplayerSecret = this.SingleplayerSecret,
            ParentPid = this.ParentPid,
            OwnerAccounts = this.OwnerAccounts,
            MaxRegistrationsPerAddress = this.MaxRegistrationsPerAddress,
            SingleplayerAllowCheats = this.SingleplayerAllowCheats,
        };

    private static void ValidateAndNormalize(HostRuntimeOptions target)
    {
        if (target.Provider == DatabaseProvider.Sqlite && string.IsNullOrWhiteSpace(target.ConnectionString))
        {
            target.ConnectionString = DefaultSqliteConnectionString;
        }

        // Audit SEC-4: Postgres has no default. A missing connection string (or leftover SQLite default) fails the boot
        // instead of using credentials written in source; the message names the variables and never echoes a value.
        if (target.Provider == DatabaseProvider.Postgres &&
            (string.IsNullOrWhiteSpace(target.ConnectionString) ||
             string.Equals(target.ConnectionString, DefaultSqliteConnectionString, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                "CARBON_DB_PROVIDER=postgres needs CARBON_DB_CONNECTION (an Npgsql connection string); there is no default. Leave CARBON_DB_PROVIDER unset for the local SQLite file.");
        }

        if (target.TickRate == 0)
        {
            throw new InvalidOperationException("HostRuntime.TickRate must be greater than 0.");
        }

        if (target.TcpPort is 0)
        {
            throw new InvalidOperationException("TcpPort must be between 1 and 65535.");
        }

        if (target.UdpPort == 0)
        {
            throw new InvalidOperationException("HostRuntime.UdpPort must be between 1 and 65535.");
        }

        if (target.GameplayEpochSeconds <= 0)
        {
            throw new InvalidOperationException("HostRuntime.GameplayEpochSeconds must be greater than 0.");
        }

        if (target.MaxRegistrationsPerAddress < 0)
        {
            throw new InvalidOperationException("HostRuntime.MaxRegistrationsPerAddress must be 0 (no limit) or greater.");
        }
    }

#if DEBUG
    /// <summary>Parses <c>level:lines</c> (e.g. <c>10:3</c>); anything malformed is zero.</summary>
    private static (byte Level, byte Lines) ParseArmorFx(string? raw)
    {
        string[] parts = (raw ?? string.Empty).Split(':', StringSplitOptions.TrimEntries);
        byte level = parts.Length > 0 && byte.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte l) ? Math.Min(l, (byte)10) : (byte)0;
        byte lines = parts.Length > 1 && byte.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out byte n) ? Math.Min(n, (byte)4) : (byte)0;
        return (level, lines);
    }

    /// <summary>Parses <c>p1,p2,...</c> durability percents (1..100; ADR-035 screenshots); <c>1</c> alone keeps the 40 % kit wear.</summary>
    private static int[] ParseWornGearPercents(string? raw)
    {
        if (raw is null || string.Equals(raw.Trim(), "1", StringComparison.Ordinal))
        {
            return [];
        }

        System.Collections.Generic.List<int> percents = [];
        foreach (string part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent) && percent is >= 1 and <= 100)
            {
                percents.Add(percent);
            }
        }

        return [.. percents];
    }

    /// <summary>Parses <c>id[xQty][+Level]</c> entries separated by commas (e.g. <c>3+10,4x40</c>); bad entries are skipped.</summary>
    private static System.Collections.Generic.List<DebugStarterItem> ParseStarterItems(string? raw)
    {
        System.Collections.Generic.List<DebugStarterItem> items = [];
        if (raw is not { Length: > 0 })
        {
            return items;
        }

        foreach (string part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string rest = part;
            byte level = 0;
            int plus = rest.IndexOf('+', StringComparison.Ordinal);
            if (plus >= 0)
            {
                if (!byte.TryParse(rest.AsSpan(plus + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out level) || level > 10)
                {
                    continue;
                }

                rest = rest[..plus];
            }

            int quantity = 1;
            int x = rest.IndexOf('x', StringComparison.Ordinal);
            if (x >= 0)
            {
                if (!int.TryParse(rest.AsSpan(x + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out quantity) || quantity <= 0)
                {
                    continue;
                }

                rest = rest[..x];
            }

            if (uint.TryParse(rest, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint id) && id > 0)
            {
                items.Add(new DebugStarterItem(id, quantity, level));
            }
        }

        return items;
    }

    private static (int X, int Y)? TryParsePair(string? raw) =>
        raw is { Length: > 0 } &&
        raw.Split(',') is [string a, string b] &&
        int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) &&
        int.TryParse(b, NumberStyles.Integer, CultureInfo.InvariantCulture, out int y)
            ? (x, y)
            : null;
#endif
}
