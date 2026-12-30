// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Profiles;

namespace Carbon.Desktop.Abstractions.Configuration.Launch;

/// <summary>Where the client keeps and finds files.</summary>
public sealed record PathOptions
{
    /// <summary>Gets the folder the screenshot key keeps the player's pictures in.</summary>
    public string PicturesFolder { get; init; } = PlayerDataFolder.Of("screenshots");

    /// <summary>Gets the folder of the player's explored maps; <see cref="string.Empty"/> stores nothing.</summary>
    public string MapsDirectory { get; init; } = PlayerDataFolder.Of("maps");

    /// <summary>
    /// Gets the file that keeps the "Remember me" account (<c>CARBON_ACCOUNT_FILE</c>; ADR-037). It holds a
    /// revocable server token, never a password. Defaults to <c>account.ini</c> in the per-user Carbon data folder.
    /// </summary>
    public string AccountFile { get; init; } = PlayerDataFolder.Of("account.ini");

    /// <summary>
    /// Gets the directory where server-sent gameplay config documents are cached (ADR-014).
    /// Cached files are re-hashed against the server manifest before use, so a stale or corrupt file is only a cache miss.
    /// </summary>
    public string ConfigCacheDirectory { get; init; } = PlayerDataFolder.Of("config-cache");

    /// <summary>
    /// Gets the directory where server-synced community mod asset blobs and temporary session packs are
    /// cached (<c>CARBON_SERVER_PACK_CACHE</c>, ADR-071).
    /// </summary>
    public string ServerAssetCacheDirectory { get; init; } = PlayerDataFolder.Of("cache", "server-packs");

    /// <summary>
    /// Gets the root directory where local offline singleplayer worlds are stored (<c>CARBON_WORLDS_DIR</c>, ADR-064).
    /// </summary>
    public string WorldsDirectory { get; init; } = PlayerDataFolder.Of("worlds");

    /// <summary>
    /// Gets the user-managed multiplayer server list file (<c>CARBON_USER_SERVERS_FILE</c>, ADR-064).
    /// </summary>
    public string UserServersFile { get; init; } = PlayerDataFolder.Of("user_servers.ini");

    /// <summary>
    /// Gets an explicit path to the local <c>Carbon.Host</c> executable for singleplayer (<c>CARBON_HOST_BINARY</c>, ADR-064).
    /// When <see langword="null"/>, <c>LocalWorld</c> searches next to the client executable and workspace build artifacts.
    /// </summary>
    public string? HostBinaryPath { get; init; }

    /// <summary>
    /// Gets the optional community mod packs directory (<c>CARBON_MODS_DIR</c>, ADR-069).
    /// Empty means check for a local <c>mods</c> folder next to executables or working directory.
    /// </summary>
    public string? ModsDirectory { get; init; }

    /// <summary>Resolves the configured <see cref="ModsDirectory"/> or returns an existing local <c>mods</c> directory if present.</summary>
    public string? ResolveEffectiveModsDirectory() =>
        Carbon.Configuration.Modding.ModDirectoryLocator.Resolve(this.ModsDirectory);
}
