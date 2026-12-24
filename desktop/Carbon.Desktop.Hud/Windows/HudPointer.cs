// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Trading;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>A left click in canvas units, with what a window may send it to.</summary>
internal readonly record struct HudPointer(
    IWorldReadModel World,
    IGameplayController Controller,
    ITraderSession Trading,
    Vector2 Mouse,
    int ViewportWidth,
    int ViewportHeight,
    bool Shift = false);
