// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Identity;
using Carbon.Abstractions.Persistence;
using Nalix.Abstractions;
using Nalix.Environment.Configuration.Binding;

namespace Carbon.Infrastructure.Configuration;

/// <summary>
/// The <c>[HostRuntime]</c> section of the operator's file: what the file may say, and nothing else. What the server runs
/// with is a <see cref="ServerLaunch"/>, read from this by <see cref="LaunchReader"/>.
/// </summary>
[IniComment("Carbon dedicated game server runtime configuration.")]
public sealed partial class HostRuntimeOptions : ConfigurationLoader
{
    /// <summary>Default local SQLite connection string for dev and tests.</summary>
    public const string DefaultSqliteConnectionString = "Data Source=carbon_world.db";

    /// <summary>Default gameplay key rotation period: ten minutes.</summary>
    public const int DefaultGameplayEpochSeconds = 600;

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
    /// manifest pushed to clients switch together. On by default.
    /// </summary>
    [IniComment("Watch gameplay config files for hot-reload changes.")]
    public bool ConfigHotReload { get; set; } = true;

    /// <summary>Gets or sets the gameplay key rotation period in seconds of server time.</summary>
    [IniComment("Gameplay entropy key rotation epoch in seconds.")]
    public int GameplayEpochSeconds { get; set; } = DefaultGameplayEpochSeconds;

    /// <summary>
    /// Gets or sets the comma/semicolon-delimited usernames automatically elevated to the <c>owner</c> role on sign-in
    /// (ADR-065).
    /// </summary>
    public string OwnerAccounts { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets how many accounts one client address may register in ten minutes (0 sets no limit). Every player
    /// behind one NAT or local proxy shares the address.
    /// </summary>
    [IniComment("Accounts one client address may register in 10 minutes; 0 = no limit.")]
    public int MaxRegistrationsPerAddress { get; set; } = RegistrationLimits.DefaultPerAddress;

    /// <summary>Binds the <c>[HostRuntime]</c> section of <paramref name="config"/>.</summary>
    internal static HostRuntimeOptions FromIni(IniConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        HostRuntimeOptions options = new();
        options.BindProperties(config, "HostRuntime");
        return options;
    }
}
