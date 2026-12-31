// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Session;

namespace Carbon.Desktop.Hud.Settings.Diagnostics;

/// <summary>What the debug panel says, as taken at one moment.</summary>
/// <param name="Fps">Frames a second.</param>
/// <param name="WorstFrameMs">The longest frame of the last second.</param>
/// <param name="Ping">The round trip to the server.</param>
/// <param name="ServerAddress">The server's host and port; <see langword="null"/> in the player's own world.</param>
/// <param name="Place">The hero's tile and biome; <see langword="null"/> outside a world.</param>
/// <param name="DrawCalls">The draw calls of a frame, without the panel's own.</param>
/// <param name="Vertices">The vertices of a frame, without the panel's own.</param>
/// <param name="GraphicsCard">The renderer the driver names.</param>
/// <param name="Quality">The graphics quality in use.</param>
/// <param name="Version">The version of the game.</param>
internal readonly record struct DebugFacts(
    int Fps,
    int WorstFrameMs,
    PingReading Ping,
    string? ServerAddress,
    HeroPlace? Place,
    long DrawCalls,
    long Vertices,
    string GraphicsCard,
    GraphicsQuality Quality,
    string Version);
