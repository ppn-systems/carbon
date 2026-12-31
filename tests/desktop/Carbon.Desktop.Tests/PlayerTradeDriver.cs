// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Tests;

/// <summary>One player trade as the scene runs it each frame: the window follows the server, then the requests do.</summary>
internal sealed class PlayerTradeDriver
{
    private readonly IWorldSession _session;
    private readonly HudOverlayRenderer _hud;

    public PlayerTradeDriver(IWorldSession session, HudOverlayRenderer hud, TimeProvider clock)
    {
        _session = session;
        _hud = hud;
        this.Requests = new TradeRequests(session.PlayerTrade, hud, clock, cue => this.SfxCue?.Invoke(cue));
        hud.PlayerTradeWindow.SfxCue += cue => this.SfxCue?.Invoke(cue);
    }

    public event Action<PlayerTradeSfxCue>? SfxCue;

    public TradeRequests Requests { get; }

    public void Sync()
    {
        _hud.PlayerTradeWindow.Sync(_session, 0f);
        this.Requests.Sync(_hud.PlayerTradeWindow.Held);
    }

    public void HandleWindowInput(in DesktopInputFrame input, int width, int height) =>
        _hud.Input.DeliverInput(_session, WindowFrames.Of(in input, width, height));
}
