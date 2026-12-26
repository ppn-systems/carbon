// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using Carbon.Contracts.Common;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Abstractions.Configuration;

/// <summary>
/// Immutable startup configuration for the modular desktop client, loaded cleanly from environment variables.
/// </summary>
public sealed class DesktopOptions
{
    /// <summary>Gets or sets the physical tile dimension in world units.</summary>
    public float TileSize { get; init; } = 32f;

    /// <summary>Gets or sets the optional starting world tile X override.</summary>
    public int? FocusTileX { get; init; }

    /// <summary>Gets or sets the optional starting world tile Y override.</summary>
    public int? FocusTileY { get; init; }

    /// <summary>
    /// Gets or sets an optional biome to frame on start (<c>CARBON_FOCUS_BIOME</c>): the camera starts on the
    /// nearest representative tile of it (see <c>BiomeLocator</c>). An explicit focus tile wins.
    /// </summary>
    public BiomeKind? FocusBiome { get; init; }

    /// <summary>Gets or sets a value indicating whether to start zoomed out for macro inspection.</summary>
    public bool MacroView { get; init; }

    /// <summary>Gets or sets the initial in-game time of day hour [0..24).</summary>
    public float StartHour { get; init; } = 9f;

    /// <summary>Gets or sets the real seconds per full in-game day cycle.</summary>
    public float DayLengthSeconds { get; init; } = 600f;

    /// <summary>Gets or sets the optional atmosphere rain override (<c>rain</c> / <c>clear</c>).</summary>
    public bool? WeatherRainOverride { get; init; }

    /// <summary>Gets the weather the ground has had before the first frame (<c>CARBON_WEATHER_PAST=rain,since</c> in seconds).</summary>
    public WeatherPast? WeatherPast { get; init; }

    /// <summary>Gets or sets the atmospheric time acceleration multiplier.</summary>
    public float TimeScale { get; init; } = 1f;

    /// <summary>Gets or sets the automated screenshot destination path.</summary>
    public string ScreenshotPath { get; init; } = Path.Combine(Environment.CurrentDirectory, "screenshots", "world_capture.bmp");

    /// <summary>Gets or sets the folder the screenshot key keeps the player's pictures in.</summary>
    public string PicturesFolder { get; init; } = PlayerDataFolder.Of("screenshots");

    /// <summary>Gets or sets the folder of the player's explored maps; <see cref="string.Empty"/> stores nothing.</summary>
    public string MapsDirectory { get; init; } = PlayerDataFolder.Of("maps");

    /// <summary>Gets or sets the count of sequential animation frames to capture after frame 20.</summary>
    public int CaptureFrames { get; init; }

    /// <summary>Gets or sets a value indicating whether the runner closes automatically after capture.</summary>
    public bool AutoExit { get; init; }

    /// <summary>Gets or sets a player panel tab to open once in the world (<c>CARBON_OPEN_PANEL=character</c>), for screenshots.</summary>
    public string? OpenPanel { get; init; }

    /// <summary>Gets or sets a fixed mouse position in window pixels (<c>CARBON_CAPTURE_MOUSE=x,y</c>), for screenshots of hover states.</summary>
    public (float X, float Y)? CaptureMouse { get; init; }

    /// <summary>
    /// Gets or sets how many in-world frames to sample for the frame-stats log (<c>CARBON_FRAME_STATS=n</c>, 0 = off).
    /// When set, <see cref="AutoExit"/> also waits for these frames.
    /// </summary>
    public int FrameStatsFrames { get; init; }

    /// <summary>
    /// Gets or sets a forced graphics quality preset (<c>CARBON_GRAPHICS_QUALITY=low|medium|high</c>; screenshots and
    /// perf runs). It wins over the saved setting and the GPU default (ADR-041). Cosmetic only.
    /// </summary>
    public string? GraphicsQualityOverride { get; init; }

    /// <summary>
    /// Gets or sets a forced window size in pixels (<c>CARBON_WINDOW_SIZE=WxH</c>, e.g. <c>1920x1080</c>). It overrides
    /// the saved display mode and size, is not fitted to the monitor and leaves the <c>window.</c> lines unwritten. The screenshot
    /// tool passes its <c>WIDTH</c> × <c>HEIGHT</c> so captures match that resolution.
    /// </summary>
    public (int Width, int Height)? WindowSize { get; init; }

    /// <summary>
    /// Gets or sets whether the menu backdrop moves (<c>CARBON_MENU_MOTION=0</c> holds it still, for players who prefer
    /// less motion; docs/art/menu-ui.md rule 15). On by default.
    /// </summary>
    public bool MenuMotion { get; init; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the scene opens the nearest trader's window once in the world
    /// (<c>CARBON_OPEN_TRADER=1</c>; screenshot tool). The capture waits for the trader's stock to arrive.
    /// </summary>
    public bool OpenTrader { get; init; }

    /// <summary>
    /// Gets or sets a value indicating whether the open trader window stages a sample basket and cart for screenshot
    /// review (<c>CARBON_TRADE_PREVIEW=basket</c>, ADR-025 D18). Visual only: nothing is sent to the server.
    /// </summary>
    public bool TradePreview { get; init; }

    /// <summary>
    /// Gets a value indicating whether the nearest furnace's window opens once the world is ready (<c>CARBON_OPEN_FURNACE=1</c>;
    /// screenshot tool, ADR-053). The capture waits for the furnace state to arrive.
    /// </summary>
    public bool OpenFurnace { get; init; }

    /// <summary>
    /// Gets how the client drives player-to-player trade by itself for screenshots (ADR-059; <c>CARBON_PLAYER_TRADE</c>):
    /// <c>target</c> targets the nearest player and leaves requests on screen, <c>invite</c> does the same and waits for one,
    /// <c>request</c> also asks them to trade,
    /// <c>accept</c> accepts requests; once a trade opens, <c>request</c> and <c>accept</c> offer their first bag stacks and
    /// some gold and lock. Every step is a real request the server checks. <see langword="null"/> when unset.
    /// </summary>
    public string? PlayerTradeAuto { get; init; }

    /// <summary>
    /// Gets how the client drives mail by itself for screenshots (ADR-110; <c>CARBON_MAIL</c>): <c>send</c> mails the nearest
    /// player a letter, <c>inbox</c> opens the first letter received, <c>claim</c> also claims it, <c>write</c> fills in a new
    /// letter to the nearest player. Every step is a real request. <see langword="null"/> when unset.
    /// </summary>
    public string? MailAuto { get; init; }

    /// <summary>
    /// Gets how the client drives a duel by itself for screenshots (ADR-084; <c>CARBON_DUEL</c>): <c>invite</c> challenges
    /// the nearest player, <c>invited</c> waits with their challenge on screen, <c>accept</c> accepts it and waits for the
    /// fight, <c>forfeit</c> accepts, fights a moment, gives up and waits for the result. Every step is a real request the
    /// server checks. <see langword="null"/> when unset.
    /// </summary>
    public string? DuelAuto { get; init; }

    /// <summary>
    /// Gets how the client drives a guild war by itself for screenshots (ADR-097; <c>CARBON_WAR</c>):
    /// <c>challenge:tag</c> challenges that guild, <c>accept</c> accepts a challenge; both sign up when asked, as does
    /// <c>signup</c>. Every step is a real request the server checks. <see langword="null"/> when unset.
    /// </summary>
    public string? GuildWarAuto { get; init; }

    /// <summary>
    /// Gets the war phase a screenshot waits for (<c>CARBON_WAR_SHOT</c>): <c>challenge</c>, <c>fight</c> or <c>result</c>.
    /// </summary>
    public string? GuildWarCapture { get; init; }

    /// <summary>Gets the screenshot automation of parties (<c>CARBON_PARTY=invite:Name|accept</c>).</summary>
    public string? PartyAuto { get; init; }

    /// <summary>
    /// Gets what a capture waits for (<c>CARBON_PARTY_SHOT</c>): <c>invite</c> for an unanswered offer, any other value
    /// for the party to form; <see langword="null"/> does not wait.
    /// </summary>
    public string? PartyCapture { get; init; }

    /// <summary>Gets the screenshot automation of rifts (<c>CARBON_RIFT=open|agree</c>).</summary>
    public string? RiftAuto { get; init; }

    /// <summary>
    /// Gets what a capture waits for (<c>CARBON_RIFT_SHOT=offer|room|boss|farewell|result</c>); <see langword="null"/> does not wait.
    /// </summary>
    public string? RiftCapture { get; init; }

    /// <summary>
    /// Gets or sets the venue at which the scene opens the repair window once in the world (ADR-028;
    /// <c>CARBON_OPEN_REPAIR=blacksmith|station</c>; screenshot tool), or <see cref="RepairVenue.None"/>.
    /// </summary>
    public RepairVenue OpenRepair { get; init; }

    /// <summary>
    /// Gets or sets the repair animation to show for screenshot review (<c>CARBON_REPAIR_PREVIEW</c>, e.g.
    /// <c>success:0.4</c>): <c>work</c> or <c>success</c>, with an optional frozen time in seconds. Visual only; nothing is
    /// sent to the server.
    /// </summary>
    public string? RepairPreview { get; init; }

    /// <summary>
    /// Gets or sets the forge animation to show for screenshot review (<c>CARBON_FORGE_PREVIEW</c>, e.g.
    /// <c>success:0.35</c>): <c>charge</c>, <c>success</c>, <c>nochange</c>, <c>downgrade</c> or <c>destroyed</c>, with an
    /// optional frozen time in seconds. It opens the forge window and plays the effect locally; nothing is sent to the
    /// server, which alone rolls real outcomes (ADR-024).
    /// </summary>
    public string? ForgePreview { get; init; }

    /// <summary>
    /// Gets or sets the Enchanting panel screenshot driver (<c>CARBON_ENCHANT_PREVIEW=&lt;count&gt;[:tooltip]</c>, ADR-052):
    /// opens the forge on its Enchant tab and sends <c>count</c> real Minor-scroll enchants for the selected item (the
    /// server validates and rolls each), then with <c>:tooltip</c> hovers the item in the inventory.
    /// </summary>
    public string? EnchantPreview { get; init; }

    /// <summary>
    /// Gets or sets an optional constant walk direction applied instead of keyboard movement
    /// (<c>CARBON_AUTO_WALK=x,y</c>; used by the screenshot tool to capture actors in motion).
    /// </summary>
    public (float X, float Y)? AutoWalk { get; init; }

    /// <summary>
    /// Gets how long the automatic walk lasts, the third value of <c>CARBON_AUTO_WALK=x,y,seconds</c>: the hero then
    /// stands, so that a capture sees what follows a walk.
    /// </summary>
    public float AutoWalkSeconds { get; init; } = float.PositiveInfinity;

    /// <summary>
    /// Gets or sets the seconds between automatic primary-action swings at the nearest monster (<c>CARBON_AUTO_ATTACK=s</c>,
    /// 0 = off; used by the screenshot tool to measure and capture combat).
    /// </summary>
    public float AutoAttackSeconds { get; init; }

    /// <summary>
    /// Gets or sets a HUD window to open before the automatic capture (<c>CARBON_CAPTURE_MODAL=settings|controls|inventory|character|skills|crafting|map</c>;
    /// used by the screenshot tool to review localized UI, ADR-023 D8). Empty when unset.
    /// </summary>
    public string CaptureModal { get; init; } = string.Empty;

    /// <summary>
    /// Gets or sets the subject the automatic capture waits for (<c>CARBON_CAPTURE_SUBJECT=monster|swim|dive</c>): a
    /// monster on screen, or the player swimming or diving. Empty when unset.
    /// </summary>
    public string CaptureSubject { get; init; } = string.Empty;

    /// <summary>
    /// Gets or sets a menu scene to capture instead of the world
    /// (<c>CARBON_CAPTURE_SCENE=start|language|options|profile|singleplayer|server|login|register</c>, ADR-074, ADR-075).
    /// Each needs <c>CARBON_AUTO_LOGIN=0</c>; <c>login</c> registers the profile name on the server first. Empty when unset.
    /// </summary>
    public string CaptureScene { get; init; } = string.Empty;

    /// <summary>
    /// Gets or sets an optional UI state the screenshot tool opens on start (<c>CARBON_UI_PREVIEW</c>):
    /// <c>inventory</c>, or <c>inventory-tooltip:N</c>, <c>inventory-split:N</c>, <c>inventory-destroy:N</c> for slot
    /// <c>N</c>, <c>death</c> (the ADR-031 death screen), or <c>chat</c> / <c>chat-idle</c> (sample chat lines with the
    /// input line open, or the panel faded; ADR-058). Purely visual; nothing is sent to the server.
    /// </summary>
    public string? UiPreview { get; init; }

    /// <summary>Gets or sets the remote dedicated server host or IP address.</summary>
    public string ServerHost { get; init; } = "127.0.0.1";

    /// <summary>Gets or sets the remote dedicated server TCP port.</summary>
    public ushort ServerTcpPort { get; init; } = 57207;

    /// <summary>Gets or sets a value indicating whether to skip interactive menus and sign in automatically using configured credentials.</summary>
    public bool AutoLogin { get; init; }

    /// <summary>Gets or sets the optional pinned X25519 server public key hex string.</summary>
    public string? ServerPublicKeyHex { get; init; }

    /// <summary>Gets or sets the account username used in online multiplayer mode.</summary>
    public string Username { get; init; } = "adventurer";

    /// <summary>Gets or sets the account password used in online multiplayer mode.</summary>
    public string Password { get; init; } = "carbon123";

    /// <summary>Gets or sets the preferred character display name when creating a starter character.</summary>
    public string CharacterName { get; init; } = "hero";

    /// <summary>
    /// Gets the body type code (<c>races.json</c>, e.g. <c>female</c>) an auto-login starter character is created with
    /// (<c>CARBON_CHARACTER_BODY</c>, screenshot capture); <see langword="null"/> keeps the race's first body (ADR-042).
    /// </summary>
    public string? CharacterBodyCode { get; init; }

    /// <summary>
    /// Gets or sets the file that keeps the "Remember me" account (<c>CARBON_ACCOUNT_FILE</c>; ADR-037). It holds a
    /// revocable server token, never a password. Defaults to <c>account.ini</c> in the per-user Carbon data folder.
    /// </summary>
    public string AccountFile { get; init; } = DefaultAccountFile();

    /// <summary>
    /// Gets or sets a value indicating whether the Server screen also offers a typed server address
    /// (<c>CARBON_DEV_SERVERS=1</c>; developers only, players pick a listed server).
    /// </summary>
    public bool CustomServerEntry { get; init; }

    /// <summary>
    /// Gets or sets the directory where server-sent gameplay config documents are cached (ADR-014).
    /// Cached files are re-hashed against the server manifest before use, so a stale or corrupt file is only a cache miss.
    /// </summary>
    public string ConfigCacheDirectory { get; init; } = DefaultConfigCacheDirectory();

    /// <summary>
    /// Gets or sets the directory where server-synced community mod asset blobs and temporary session packs are
    /// cached (<c>CARBON_SERVER_PACK_CACHE</c>, ADR-071).
    /// </summary>
    public string ServerAssetCacheDirectory { get; init; } = DefaultServerAssetCacheDirectory();

    /// <summary>
    /// Gets or sets the root directory where local offline singleplayer worlds are stored (<c>CARBON_WORLDS_DIR</c>, ADR-064).
    /// </summary>
    public string WorldsDirectory { get; init; } = DefaultWorldsDirectory();

    /// <summary>
    /// Gets or sets the user-managed multiplayer server list file (<c>CARBON_USER_SERVERS_FILE</c>, ADR-064).
    /// </summary>
    public string UserServersFile { get; init; } = DefaultUserServersFile();

    /// <summary>
    /// Gets or sets an explicit path to the local <c>Carbon.Host</c> executable for singleplayer (<c>CARBON_HOST_BINARY</c>, ADR-064).
    /// When <see langword="null"/>, <c>LocalWorld</c> searches next to the client executable and workspace build artifacts.
    /// </summary>
    public string? HostBinaryPath { get; init; }

    /// <summary>
    /// Gets or sets the optional community mod packs directory (<c>CARBON_MODS_DIR</c>, ADR-069).
    /// Empty means check for a local <c>mods</c> folder next to executables or working directory.
    /// </summary>
    public string? ModsDirectory { get; init; }

    /// <summary>
    /// Resolves the configured <see cref="ModsDirectory"/> or returns an existing local <c>mods</c> directory if present.
    /// </summary>
    public string? ResolveEffectiveModsDirectory() =>
        Carbon.Configuration.Modding.ModDirectoryLocator.Resolve(this.ModsDirectory);

    /// <summary>
    /// Parses desktop client options from standard <c>CARBON_*</c> environment variables.
    /// </summary>
    /// <param name="readEnv">Optional environment reader (defaults to <see cref="Environment.GetEnvironmentVariable(string)"/>).</param>
    /// <returns>Configured <see cref="DesktopOptions"/>.</returns>
    public static DesktopOptions FromEnvironment(Func<string, string?>? readEnv = null)
    {
        Func<string, string?> get = readEnv ?? Environment.GetEnvironmentVariable;


        int? focusX = null;
        int? focusY = null;
        if (get("CARBON_FOCUS_TILE") is { Length: > 0 } focus &&
            focus.Split(',') is [string fx, string fy] &&
            int.TryParse(fx, NumberStyles.Integer, CultureInfo.InvariantCulture, out int px) &&
            int.TryParse(fy, NumberStyles.Integer, CultureInfo.InvariantCulture, out int py))
        {
            focusX = px;
            focusY = py;
        }

        BiomeKind? focusBiome = Enum.TryParse(get("CARBON_FOCUS_BIOME"), ignoreCase: true, out BiomeKind parsedBiome) &&
            Enum.IsDefined(parsedBiome)
            ? parsedBiome
            : null;

        float startHour = float.TryParse(get("CARBON_TIME_OF_DAY"), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedHour)
            ? parsedHour
            : 9f;

        float dayLength = float.TryParse(get("CARBON_DAY_LENGTH"), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedLen)
            ? parsedLen
            : 600f;

        bool? rain = get("CARBON_WEATHER") switch
        {
            "rain" => true,
            "clear" => false,
            _ => null,
        };

        WeatherPast? weatherPast = ParsePoint(get("CARBON_WEATHER_PAST")) is (float rainFor, float since)
            ? new WeatherPast(rainFor, since)
            : null;

        float timeScale = float.TryParse(get("CARBON_TIME_SCALE"), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedScale)
            ? Math.Clamp(parsedScale, 0.1f, 1000f)
            : 1f;

        string screenshotPath = get("CARBON_SCREENSHOT_PATH") is { Length: > 0 } customPath
            ? customPath
            : Path.Combine(Environment.CurrentDirectory, "screenshots", "world_capture.bmp");

        int captureFrames = int.TryParse(get("CARBON_CAPTURE_FRAMES"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedFrames)
            ? Math.Clamp(parsedFrames, 0, 240)
            : 0;


        (string? walk, float walkSeconds) = SplitWalk(get("CARBON_AUTO_WALK"));

        int frameStatsFrames = int.TryParse(get("CARBON_FRAME_STATS"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedStats)
            ? Math.Clamp(parsedStats, 0, 100_000)
            : 0;


        string serverHost = get("CARBON_SERVER_HOST") is { Length: > 0 } host ? host.Trim() : "127.0.0.1";
        ushort serverTcpPort = ushort.TryParse(get("CARBON_TCP_PORT") ?? get("CARBON_SERVER_PORT"), NumberStyles.Integer, CultureInfo.InvariantCulture, out ushort parsedPort) && parsedPort > 0
            ? parsedPort
            : (ushort)57207;

        if (get("CARBON_SERVER_URL") is { Length: > 0 } rawUrl &&
            Uri.TryCreate(rawUrl.Trim(), UriKind.Absolute, out Uri? parsedUri))
        {
            if (!string.IsNullOrWhiteSpace(parsedUri.Host))
            {
                serverHost = parsedUri.Host;
            }

            if (parsedUri.Port > 0)
            {
                serverTcpPort = (ushort)parsedUri.Port;
            }
        }

        string? serverKey = get("CARBON_SERVER_PUBLIC_KEY") is { Length: > 0 } key ? key.Trim() : null;
        string username = get("CARBON_USERNAME") is { Length: > 0 } user ? user.Trim() : "adventurer";
        string password = get("CARBON_PASSWORD") is { Length: > 0 } pass ? pass : "carbon123";
        string charName = get("CARBON_CHARACTER") is { Length: > 0 } ch ? ch.Trim() : "hero";
        string configCache = get("CARBON_CONFIG_CACHE") is { Length: > 0 } cache ? cache.Trim() : DefaultConfigCacheDirectory();
        string serverAssetCache = get("CARBON_SERVER_PACK_CACHE") is { Length: > 0 } packCache
            ? packCache.Trim()
            : DefaultServerAssetCacheDirectory();

        return new DesktopOptions
        {
            FocusTileX = focusX,
            FocusTileY = focusY,
            FocusBiome = focusBiome,
            MacroView = string.Equals(get("CARBON_MACRO_VIEW"), "1", StringComparison.Ordinal),
            StartHour = startHour,
            DayLengthSeconds = dayLength,
            WeatherRainOverride = rain,
            WeatherPast = weatherPast,
            TimeScale = timeScale,
            ScreenshotPath = screenshotPath,
            CaptureFrames = captureFrames,
            FrameStatsFrames = frameStatsFrames,
            GraphicsQualityOverride = get("CARBON_GRAPHICS_QUALITY") is { Length: > 0 } quality ? quality.Trim() : null,
            WindowSize = ParseSize(get("CARBON_WINDOW_SIZE")),
            MenuMotion = !string.Equals(get("CARBON_MENU_MOTION")?.Trim(), "0", StringComparison.Ordinal),
            AutoExit = string.Equals(get("CARBON_AUTO_EXIT"), "1", StringComparison.Ordinal),
            OpenTrader = string.Equals(get("CARBON_OPEN_TRADER"), "1", StringComparison.Ordinal),
            TradePreview = string.Equals(get("CARBON_TRADE_PREVIEW"), "basket", StringComparison.Ordinal),
            OpenFurnace = string.Equals(get("CARBON_OPEN_FURNACE"), "1", StringComparison.Ordinal),
            PlayerTradeAuto = get("CARBON_PLAYER_TRADE") is { Length: > 0 } playerTrade ? playerTrade.Trim().ToLowerInvariant() : null,
            MailAuto = get("CARBON_MAIL") is { Length: > 0 } mail ? mail.Trim().ToLowerInvariant() : null,
            DuelAuto = get("CARBON_DUEL") is { Length: > 0 } duel ? duel.Trim().ToLowerInvariant() : null,
            GuildWarAuto = get("CARBON_WAR") is { Length: > 0 } war ? war.Trim().ToLowerInvariant() : null,
            PartyAuto = get("CARBON_PARTY") is { Length: > 0 } party ? party.Trim() : null,
            PartyCapture = get("CARBON_PARTY_SHOT") is { Length: > 0 } partyShot ? partyShot.Trim().ToLowerInvariant() : null,
            RiftAuto = get("CARBON_RIFT") is { Length: > 0 } rift ? rift.Trim().ToLowerInvariant() : null,
            RiftCapture = get("CARBON_RIFT_SHOT") is { Length: > 0 } riftShot ? riftShot.Trim().ToLowerInvariant() : null,
            GuildWarCapture = get("CARBON_WAR_SHOT") is { Length: > 0 } shot ? shot.Trim().ToLowerInvariant() : null,
            OpenRepair = get("CARBON_OPEN_REPAIR") switch
            {
                "blacksmith" => RepairVenue.Blacksmith,
                "station" => RepairVenue.Station,
                _ => RepairVenue.None,
            },
            RepairPreview = get("CARBON_REPAIR_PREVIEW") is { Length: > 0 } repairPreview ? repairPreview.Trim() : null,
            AutoWalk = ParsePoint(walk),
            AutoWalkSeconds = walkSeconds,
            AutoAttackSeconds = float.TryParse(get("CARBON_AUTO_ATTACK"), NumberStyles.Float, CultureInfo.InvariantCulture, out float autoAttack)
                ? Math.Clamp(autoAttack, 0f, 60f)
                : 0f,
            OpenPanel = get("CARBON_OPEN_PANEL") is { Length: > 0 } panel ? panel.Trim() : null,
            CaptureMouse = ParsePoint(get("CARBON_CAPTURE_MOUSE")),
            CaptureModal = get("CARBON_CAPTURE_MODAL") is { Length: > 0 } modal ? modal.Trim().ToLowerInvariant() : string.Empty,
            CaptureSubject = get("CARBON_CAPTURE_SUBJECT") is { Length: > 0 } captureSubject ? captureSubject.Trim().ToLowerInvariant() : string.Empty,
            CaptureScene = get("CARBON_CAPTURE_SCENE") is { Length: > 0 } captureScene ? captureScene.Trim().ToLowerInvariant() : string.Empty,
            ForgePreview = get("CARBON_FORGE_PREVIEW") is { Length: > 0 } forgePreview ? forgePreview.Trim() : null,
            EnchantPreview = get("CARBON_ENCHANT_PREVIEW") is { Length: > 0 } enchantPreview ? enchantPreview.Trim() : null,
            UiPreview = get("CARBON_UI_PREVIEW") is { Length: > 0 } preview ? preview.Trim() : null,
            ServerHost = serverHost,
            ServerTcpPort = serverTcpPort,
            AutoLogin = string.Equals(get("CARBON_AUTO_LOGIN"), "1", StringComparison.Ordinal),
            ServerPublicKeyHex = serverKey,
            Username = username,
            Password = password,
            CharacterName = charName,
            CharacterBodyCode = get("CARBON_CHARACTER_BODY") is { Length: > 0 } body ? body.Trim() : null,
            ConfigCacheDirectory = configCache,
            ServerAssetCacheDirectory = serverAssetCache,
            AccountFile = get("CARBON_ACCOUNT_FILE") is { Length: > 0 } accountFile ? accountFile.Trim() : DefaultAccountFile(),
            CustomServerEntry = string.Equals(get("CARBON_DEV_SERVERS"), "1", StringComparison.Ordinal),
            WorldsDirectory = get("CARBON_WORLDS_DIR") is { Length: > 0 } worldsDir ? worldsDir.Trim() : DefaultWorldsDirectory(),
            UserServersFile = get("CARBON_USER_SERVERS_FILE") is { Length: > 0 } userServers ? userServers.Trim() : DefaultUserServersFile(),
            HostBinaryPath = get("CARBON_HOST_BINARY") is { Length: > 0 } hostBinary ? hostBinary.Trim() : null,
            ModsDirectory = get("CARBON_MODS_DIR") is { Length: > 0 } modsDir ? modsDir.Trim() : null,
        };
    }

    private static string DefaultAccountFile() => PlayerDataFolder.Of("account.ini");

    private static string DefaultConfigCacheDirectory() => PlayerDataFolder.Of("config-cache");

    private static string DefaultServerAssetCacheDirectory() => PlayerDataFolder.Of("cache", "server-packs");

    private static string DefaultWorldsDirectory() => PlayerDataFolder.Of("worlds");

    private static string DefaultUserServersFile() => PlayerDataFolder.Of("user_servers.ini");

    /// <summary>Parses a <c>WxH</c> size between 320 × 200 and 7680 × 4320, or returns <see langword="null"/>.</summary>
    private static (int Width, int Height)? ParseSize(string? value) =>
        value is { Length: > 0 } &&
        value.Trim().ToLowerInvariant().Split('x') is [string w, string h] &&
        int.TryParse(w, NumberStyles.Integer, CultureInfo.InvariantCulture, out int width) &&
        int.TryParse(h, NumberStyles.Integer, CultureInfo.InvariantCulture, out int height) &&
        width is >= 320 and <= 7680 && height is >= 200 and <= 4320
            ? (width, height)
            : null;

    /// <summary>Parses an <c>x,y</c> pair (invariant culture), or returns <see langword="null"/> when unset or malformed.</summary>
    private static (float X, float Y)? ParsePoint(string? value) =>
        value is { Length: > 0 } &&
        value.Split(',') is [string x, string y] &&
        float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out float px) &&
        float.TryParse(y, NumberStyles.Float, CultureInfo.InvariantCulture, out float py)
            ? (px, py)
            : null;

    private static (string? Direction, float Seconds) SplitWalk(string? value) =>
        value?.Split(',') is [string x, string y, string seconds] &&
        float.TryParse(seconds, NumberStyles.Float, CultureInfo.InvariantCulture, out float lasts)
            ? ($"{x},{y}", lasts)
            : (value, float.PositiveInfinity);
}
