// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.App.Abstractions.Configuration.Profiles;

namespace Carbon.App.Abstractions.Configuration.Launch;

/// <summary>Where the client keeps and finds files.</summary>
public sealed record PathOptions
{
    private readonly Func<string?, string?> _findModsFolder;

    /// <summary>Initializes a new instance of the <see cref="PathOptions"/> class with the places in the real player's folder.</summary>
    public PathOptions()
        : this(PlayerDataFolder.Of(), static set => Carbon.Configuration.Modding.ModDirectoryLocator.Resolve(set))
    {
    }

    /// <summary>Initializes a new instance of the <see cref="PathOptions"/> class.</summary>
    /// <param name="playerFolder">The folder of the player's files, made by the machine; it need not exist yet.</param>
    /// <param name="findModsFolder">
    /// Finds the mods folder: given <see cref="ModsDirectory"/>, answers the folder in effect, or <see langword="null"/>
    /// when there is none. Asked each time, since the folder may appear while the client runs.
    /// </param>
    public PathOptions(string playerFolder, Func<string?, string?> findModsFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(playerFolder);
        _findModsFolder = findModsFolder ?? throw new ArgumentNullException(nameof(findModsFolder));
        this.PlayerFolder = playerFolder;
        this.PicturesFolder = Path.Combine(playerFolder, "screenshots");
        this.MapsDirectory = Path.Combine(playerFolder, "maps");
        this.AccountFile = Path.Combine(playerFolder, "account.ini");
        this.ConfigCacheDirectory = Path.Combine(playerFolder, "config-cache");
        this.ServerAssetCacheDirectory = Path.Combine(playerFolder, "cache", "server-packs");
        this.WorldsDirectory = Path.Combine(playerFolder, "worlds");
        this.UserServersFile = Path.Combine(playerFolder, "user_servers.ini");
    }

    /// <summary>Gets the folder of the player's files, under which the places below start.</summary>
    public string PlayerFolder { get; }

    /// <summary>Gets the folder the screenshot key keeps the player's pictures in.</summary>
    public string PicturesFolder { get; init; }

    /// <summary>Gets the folder of the player's explored maps; <see cref="string.Empty"/> stores nothing.</summary>
    public string MapsDirectory { get; init; }

    /// <summary>
    /// Gets the file that keeps the "Remember me" account (<c>CARBON_ACCOUNT_FILE</c>; ADR-037). It holds a
    /// revocable server token, never a password. Defaults to <c>account.ini</c> in the per-user Carbon data folder.
    /// </summary>
    public string AccountFile { get; init; }

    /// <summary>
    /// Gets the directory where server-sent gameplay config documents are cached (ADR-014).
    /// Cached files are re-hashed against the server manifest before use, so a stale or corrupt file is only a cache miss.
    /// </summary>
    public string ConfigCacheDirectory { get; init; }

    /// <summary>
    /// Gets the directory where server-synced community mod asset blobs and temporary session packs are
    /// cached (<c>CARBON_SERVER_PACK_CACHE</c>, ADR-071).
    /// </summary>
    public string ServerAssetCacheDirectory { get; init; }

    /// <summary>
    /// Gets the root directory where local offline singleplayer worlds are stored (<c>CARBON_WORLDS_DIR</c>, ADR-064).
    /// </summary>
    public string WorldsDirectory { get; init; }

    /// <summary>
    /// Gets the user-managed multiplayer server list file (<c>CARBON_USER_SERVERS_FILE</c>, ADR-064).
    /// </summary>
    public string UserServersFile { get; init; }

    /// <summary>
    /// Gets an explicit path to the local <c>Carbon.Host</c> executable for singleplayer (<c>CARBON_HOST_BINARY</c>, ADR-064).
    /// When <see langword="null"/>, the machine searches next to the client executable and workspace build artifacts.
    /// </summary>
    public string? HostBinaryPath { get; init; }

    /// <summary>
    /// Gets the optional community mod packs directory (<c>CARBON_MODS_DIR</c>, ADR-069).
    /// Empty means the machine looks for one of its own.
    /// </summary>
    public string? ModsDirectory { get; init; }

    /// <summary>Gets the mods folder in effect: <see cref="ModsDirectory"/>, else the one the machine finds, else <see langword="null"/>.</summary>
    public string? ResolveEffectiveModsDirectory() => _findModsFolder(this.ModsDirectory);
}
