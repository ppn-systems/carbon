// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Trading;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The pointer in canvas units, with what a window may send a click, a wheel turn or Enter to.</summary>
internal readonly record struct HudPointer(
    IWorldReadModel World,
    IGameplayController Controller,
    ITraderSession Trading,
    ISocialSession Social,
    Vector2 Mouse,
    int ViewportWidth,
    int ViewportHeight,
    bool Shift = false,
    HudMouseButton Button = HudMouseButton.Left)
{
    /// <summary>Gets the chat session, read only by a window that writes to it.</summary>
    public IChatSession Chat => this.Controller.Chat;
}
