// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.Contracts.Items.Forge;
using Carbon.Maps.Biomes;

namespace Carbon.App.Abstractions.Configuration.Launch;

/// <summary>Builds the groups of <see cref="DesktopOptions"/> from the words: which variable fills what, its range and its default.</summary>
internal static class LaunchOptionsBuilder
{
    public static DesktopOptions Build(EnvironmentWords words, PathOptions paths, ResourceRoots resources) => new(Paths(words, paths), resources)
    {
        Server = Server(words),
        View = View(words),
        Automation = Automation(words),
    };

    private static ServerOptions Server(EnvironmentWords words)
    {
        ServerOptions shipped = new();
        string host = words.Text("CARBON_SERVER_HOST") ?? shipped.ServerHost;
        // A set but empty CARBON_TCP_PORT does not fall back to the older name.
        ushort port = ushort.TryParse(words.Value("CARBON_TCP_PORT") ?? words.Value("CARBON_SERVER_PORT"),
            System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out ushort asked) && asked > 0
            ? asked
            : shipped.ServerTcpPort;

        // The address says the host and the port it has, over the two above.
        if (words.Raw("CARBON_SERVER_URL") is { } url && Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? address))
        {
            host = string.IsNullOrWhiteSpace(address.Host) ? host : address.Host;
            port = address.Port > 0 ? (ushort)address.Port : port;
        }

        return shipped with
        {
            ServerHost = host,
            ServerTcpPort = port,
            ServerPublicKeyHex = words.Text("CARBON_SERVER_PUBLIC_KEY"),
            AutoLogin = words.Switch("CARBON_AUTO_LOGIN"),
            Username = words.Text("CARBON_USERNAME") ?? shipped.Username,
            Password = words.Raw("CARBON_PASSWORD") ?? shipped.Password,
            CharacterName = words.Text("CARBON_CHARACTER") ?? shipped.CharacterName,
            CharacterBodyCode = words.Text("CARBON_CHARACTER_BODY"),
        };
    }

    private static PathOptions Paths(EnvironmentWords words, PathOptions shipped)
    {
        return shipped with
        {
            AccountFile = words.Text("CARBON_ACCOUNT_FILE") ?? shipped.AccountFile,
            ConfigCacheDirectory = words.Text("CARBON_CONFIG_CACHE") ?? shipped.ConfigCacheDirectory,
            ServerAssetCacheDirectory = words.Text("CARBON_SERVER_PACK_CACHE") ?? shipped.ServerAssetCacheDirectory,
            WorldsDirectory = words.Text("CARBON_WORLDS_DIR") ?? shipped.WorldsDirectory,
            UserServersFile = words.Text("CARBON_USER_SERVERS_FILE") ?? shipped.UserServersFile,
            HostBinaryPath = words.Text("CARBON_HOST_BINARY"),
            ModsDirectory = words.Text("CARBON_MODS_DIR"),
        };
    }

    private static ViewOptions View(EnvironmentWords words)
    {
        ViewOptions shipped = new();
        return shipped with
        {
            Language = words.Raw("CARBON_LANG"),
            WindowSize = words.Size("CARBON_WINDOW_SIZE"),
            FocusTile = words.Tile("CARBON_FOCUS_TILE"),
            FocusBiome = Enum.TryParse(words.Value("CARBON_FOCUS_BIOME"), ignoreCase: true, out BiomeKind biome) && Enum.IsDefined(biome)
                ? biome
                : null,
            MacroView = words.Switch("CARBON_MACRO_VIEW"),
            StartHour = words.Number("CARBON_TIME_OF_DAY") ?? shipped.StartHour,
            DayLengthSeconds = words.Number("CARBON_DAY_LENGTH") ?? shipped.DayLengthSeconds,
            WeatherRainOverride = words.Value("CARBON_WEATHER") switch
            {
                "rain" => true,
                "clear" => false,
                _ => null,
            },
            WeatherPast = words.Point("CARBON_WEATHER_PAST") is (float rainFor, float since) ? new WeatherPast(rainFor, since) : null,
            TimeScale = words.Number("CARBON_TIME_SCALE") is float scale ? Math.Clamp(scale, 0.1f, 1000f) : shipped.TimeScale,
            GraphicsQualityOverride = words.Text("CARBON_GRAPHICS_QUALITY"),
            MenuMotion = !string.Equals(words.Value("CARBON_MENU_MOTION")?.Trim(), "0", StringComparison.Ordinal),
        };
    }

    private static AutomationOptions Automation(EnvironmentWords words)
    {
        ((float X, float Y)? walk, float walkSeconds) = words.Walk("CARBON_AUTO_WALK");
        return new AutomationOptions
        {
            CaptureFrames = Math.Clamp(words.Whole("CARBON_CAPTURE_FRAMES") ?? 0, 0, 240),
            AutoExit = words.Switch("CARBON_AUTO_EXIT"),
            FrameStatsFrames = Math.Clamp(words.Whole("CARBON_FRAME_STATS") ?? 0, 0, 100_000),
            OpenTrader = words.Switch("CARBON_OPEN_TRADER"),
            TradePreview = string.Equals(words.Value("CARBON_TRADE_PREVIEW"), "basket", StringComparison.Ordinal),
            OpenFurnace = words.Switch("CARBON_OPEN_FURNACE"),
            OpenRepair = words.Value("CARBON_OPEN_REPAIR") switch
            {
                "blacksmith" => RepairVenue.Blacksmith,
                "station" => RepairVenue.Station,
                _ => RepairVenue.None,
            },
            RepairPreview = words.Text("CARBON_REPAIR_PREVIEW"),
            ForgePreview = words.Text("CARBON_FORGE_PREVIEW"),
            ForgeSeries = words.Number("CARBON_FORGE_SERIES") is float series ? (byte)Math.Clamp(series, 0f, 100f) : (byte)0,
            ForgeSeriesAsk = words.Switch("CARBON_FORGE_SERIES_ASK"),
            ForgeDrill = words.Number("CARBON_FORGE_DRILL") is float drill ? (int)Math.Clamp(drill, 0f, 100f) : null,
            ForgeDrillFrames = words.Number("CARBON_FORGE_DRILL_FRAMES") is float frames ? (int)Math.Clamp(frames, 0f, 600f) : 0,
            EnchantPreview = words.Text("CARBON_ENCHANT_PREVIEW"),
            UiPreview = words.Text("CARBON_UI_PREVIEW"),
            CaptureModal = words.Word("CARBON_CAPTURE_MODAL") ?? string.Empty,
            PlayerTradeAuto = words.Word("CARBON_PLAYER_TRADE"),
            MailAuto = words.Word("CARBON_MAIL"),
            DuelAuto = words.Word("CARBON_DUEL"),
            GuildWarAuto = words.Word("CARBON_WAR"),
            GuildWarCapture = words.Word("CARBON_WAR_SHOT"),
            // The one word of this kind that keeps its case.
            PartyAuto = words.Text("CARBON_PARTY"),
            PartyCapture = words.Word("CARBON_PARTY_SHOT"),
            RiftAuto = words.Word("CARBON_RIFT"),
            RiftCapture = words.Word("CARBON_RIFT_SHOT"),
            AutoRest = words.Switch("CARBON_AUTO_REST"),
            AutoWalk = walk,
            AutoWalkSeconds = walkSeconds,
            AutoAttackSeconds = words.Number("CARBON_AUTO_ATTACK") is float swing ? Math.Clamp(swing, 0f, 60f) : 0f,
        };
    }
}
