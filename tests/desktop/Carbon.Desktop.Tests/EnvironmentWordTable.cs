// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What is asked of every variable of the client's start: unset is the base, then usable, unusable, at and beyond a range,
/// blank and with spaces. A case of several variables is written <c>A=1;B=2</c>.
/// </summary>
internal static class EnvironmentWordTable
{
    private static readonly string[] s_flags = ["1", "0", "true", " 1 ", "", "   "];
    private static readonly string[] s_words = ["Invite", "  Accept:Tag  ", "", "   "];
    private static readonly string[] s_paths = ["/tmp/a b", "  relative/dir  ", "", "   "];
    private static readonly string[] s_points = ["1,2", "-1.5,2e3", " 1 , 2 ", "1", "1,2,3", "a,b", "1;2", "", "   "];

    public static IEnumerable<(string Variable, string[] Values)> Rows() =>
    [
        ("CARBON_LANG", ["vi", "xx", " vi ", "", "   "]),
        ("CARBON_FOCUS_TILE", ["12,-7", " 12 , -7 ", "1.5,2", "12", "1,2,3", "a,b", "", "   "]),
        ("CARBON_FOCUS_BIOME", ["RedMesa", "redmesa", " RedMesa ", "0", "999", "Moon", "", "   "]),
        ("CARBON_MACRO_VIEW", s_flags),
        ("CARBON_TIME_OF_DAY", ["0", "17.5", " 6 ", "24", "99", "-3", "noon", "", "   "]),
        ("CARBON_DAY_LENGTH", ["120", " 30 ", "0", "-5", "long", "", "   "]),
        ("CARBON_WEATHER", ["rain", "clear", "Rain", " rain ", "fog", "", "   "]),
        ("CARBON_WEATHER_PAST", s_points),
        ("CARBON_TIME_SCALE", ["5", " 2 ", "0.1", "0", "-4", "1000", "5000", "fast", "", "   "]),
        ("CARBON_SCREENSHOT_PATH", s_paths),
        ("CARBON_CAPTURE_FRAMES", ["30", " 7 ", "0", "-1", "240", "241", "2.5", "many", "", "   "]),
        ("CARBON_FRAME_STATS", ["360", "0", "-1", "100000", "100001", "all", "", "   "]),
        ("CARBON_GRAPHICS_QUALITY", ["low", "  High  ", "ultra", "", "   "]),
        ("CARBON_WINDOW_SIZE", ["1920x1080", " 2560X1440 ", "320x200", "319x200", "320x199", "7680x4320", "7681x4320", "7680x4321", "1920", "wide", "", "   "]),
        ("CARBON_MENU_MOTION", s_flags),
        ("CARBON_AUTO_EXIT", s_flags),
        ("CARBON_OPEN_TRADER", s_flags),
        ("CARBON_TRADE_PREVIEW", ["basket", "Basket", " basket ", "1", ""]),
        ("CARBON_OPEN_FURNACE", s_flags),
        ("CARBON_PLAYER_TRADE", s_words),
        ("CARBON_MAIL", s_words),
        ("CARBON_DUEL", s_words),
        ("CARBON_WAR", s_words),
        ("CARBON_PARTY", s_words),
        ("CARBON_PARTY_SHOT", s_words),
        ("CARBON_RIFT", s_words),
        ("CARBON_RIFT_SHOT", s_words),
        ("CARBON_WAR_SHOT", s_words),
        ("CARBON_OPEN_REPAIR", ["blacksmith", "station", "Station", " station ", "anvil", "", "   "]),
        ("CARBON_REPAIR_PREVIEW", s_words),
        ("CARBON_AUTO_WALK", ["1,0.5", "1,0.5,3", "1,0.5,0", "1,0.5,-2", "1,0.5,x", "1", "a,b", " 1 , 0 , 2 ", "", "   "]),
        ("CARBON_AUTO_ATTACK", ["0.55", " 2 ", "60", "500", "-1", "fast", "", "   "]),
        ("CARBON_CAPTURE_MOUSE", s_points),
        ("CARBON_CAPTURE_MODAL", s_words),
        ("CARBON_CAPTURE_SUBJECT", s_words),
        ("CARBON_CAPTURE_SCENE", s_words),
        ("CARBON_FORGE_PREVIEW", s_words),
        ("CARBON_ENCHANT_PREVIEW", s_words),
        ("CARBON_UI_PREVIEW", s_words),
        ("CARBON_SERVER_HOST", ["play.example", "  10.0.0.2  ", "", "   "]),
        ("CARBON_TCP_PORT", ["1", " 80 ", "65535", "65536", "0", "-1", "port", "", "   "]),
        ("CARBON_SERVER_PORT", ["9000", "0", "port", ""]),
        ("CARBON_TCP_PORT=1111;CARBON_SERVER_PORT=2222", [string.Empty]),
        ("CARBON_TCP_PORT=;CARBON_SERVER_PORT=2222", [string.Empty]),
        ("CARBON_SERVER_URL", ["tcp://play.example:700", "  tcp://play.example:700  ", "tcp://play.example", "http://play.example", "play.example:700", "file:///x", "", "   "]),
        ("CARBON_SERVER_HOST=a.example;CARBON_TCP_PORT=5;CARBON_SERVER_URL=tcp://b.example", [string.Empty]),
        ("CARBON_AUTO_LOGIN", s_flags),
        ("CARBON_SERVER_PUBLIC_KEY", s_words),
        ("CARBON_USERNAME", s_words),
        ("CARBON_PASSWORD", s_words),
        ("CARBON_CHARACTER", s_words),
        ("CARBON_CHARACTER_BODY", s_words),
        ("CARBON_CONFIG_CACHE", s_paths),
        ("CARBON_SERVER_PACK_CACHE", s_paths),
        ("CARBON_ACCOUNT_FILE", s_paths),
        ("CARBON_WORLDS_DIR", s_paths),
        ("CARBON_USER_SERVERS_FILE", s_paths),
        ("CARBON_HOST_BINARY", s_paths),
        ("CARBON_MODS_DIR", s_paths),
    ];
}
