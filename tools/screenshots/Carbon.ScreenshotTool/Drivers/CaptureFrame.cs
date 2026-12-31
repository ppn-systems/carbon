// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.ScreenshotTool.Drivers;

/// <summary>One drawn frame of the world, as the drivers see it.</summary>
/// <param name="Frame">Frames rendered so far.</param>
/// <param name="Remotes">The entities around the player.</param>
/// <param name="Water">The local player's water state.</param>
/// <param name="WorldToScreen">Maps a world position to window pixels.</param>
/// <param name="Window">Window size in pixels.</param>
/// <param name="PlayerDead">Whether the player is downed.</param>
/// <param name="PlayerFallen">Whether the player lies in a rift run waiting to be raised.</param>
internal readonly record struct CaptureFrame(
    int Frame,
    IReadOnlyList<RemoteEntityView> Remotes,
    WaterView Water,
    Func<Vector2, Vector2> WorldToScreen,
    Vector2 Window,
    bool PlayerDead,
    bool PlayerFallen);
