// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Hud.Common;

/// <summary>The frame an item card is drawn on: a window's or a page's, as each of them hands it out.</summary>
internal readonly record struct CardSurface(
    CardCanvas Canvas,
    IWorldReadModel World,
    int ViewportWidth,
    int ViewportHeight,
    float Time,
    GraphicsQuality Quality);
