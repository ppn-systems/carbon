// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Diagnostics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Hud.Settings.Diagnostics;

namespace Carbon.ScreenshotTool;

/// <summary>The ping, the debug facts and the log lines a picture shows: the scenario's, so no machine's numbers get in.</summary>
internal static class CaptureDebugSample
{
    /// <summary>Reads <c>CARBON_CAPTURE_PING</c>.</summary>
    public static PingReading Ping(string? word)
    {
        if (string.Equals(word, "none", StringComparison.Ordinal))
        {
            return PingReading.Unknown;
        }

        int ms = int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out int given) ? given : 42;
        return new PingReading(PingState.Measured, ms, ms + 2, ms + 19, 0);
    }

    /// <summary>Gets the facts of a steady frame over the Lush Plains.</summary>
    public static DebugFacts Facts(PingReading ping) => new(
        60,
        18,
        ping,
        "play.example.net:57206",
        new HeroPlace(128, -64, "biome.lush_plains"),
        212,
        48_630,
        "Mesa Intel(R) UHD Graphics 620 (KBL GT2)",
        GraphicsQuality.High,
        "1.0.0");

    /// <summary>Gets diagnostics whose ring holds a few lines of a session, one of them an error.</summary>
    public static RunDiagnostics Diagnostics()
    {
        LogRing ring = new();
        ReadOnlySpan<string> lines =
        [
            "=== CARBON ONLINE DESKTOP ===",
            "Target Server: play.example.net:57206 (TCP + Authenticated UDP)",
            "[Auth] Signed in.",
            "[Net] Entered the world.",
            "[Biome] Entered: Lush Plains      (Speed: 100%)",
            "[Topography] Elevation level: 1",
            "[Net] UDP link timed out; asking again.",
            "[Net] UDP link is back.",
            "[Structure] Entered: Watchtower | Roofed: False",
        ];
        DateTimeOffset at = new(2026, 1, 1, 9, 41, 3, TimeSpan.Zero);
        for (int i = 0; i < lines.Length; i++)
        {
            ring.Take(new LogLine(at.AddSeconds(i * 7), lines[i], IsError: i == 6));
        }

        return new RunDiagnostics(ring, string.Empty);
    }
}
