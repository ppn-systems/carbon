// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.PlayerTrade;

/// <summary>
/// The scene's side of player-to-player trade (ADR-059): mirrors the server's trade into the HUD and orders the parts of a
/// frame. Closing the window cancels the trade. Every request is checked again by the server; the window always shows the
/// server's state.
/// </summary>
internal sealed class PlayerTradeInteraction
{
    private readonly IWorldSession _session;
    private readonly HudOverlayRenderer _hud;
    private readonly TradeWindowHand _hand;
    private bool _shown;

    /// <summary>Initializes the trade's side of the scene.</summary>
    /// <param name="session">World session.</param>
    /// <param name="hud">HUD that draws the trade UI.</param>
    /// <param name="options">Desktop options (the screenshot tool's <c>CARBON_PLAYER_TRADE</c>).</param>
    /// <param name="clock">Client clock.</param>
    public PlayerTradeInteraction(IWorldSession session, HudOverlayRenderer hud, DesktopOptions options, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(hud);
        ArgumentNullException.ThrowIfNull(options);
        TimeProvider time = clock ?? TimeProvider.System;
        _session = session;
        _hud = hud;
        _hand = new TradeWindowHand(session, hud, time, this.Voice);
        this.Requests = new TradeRequests(session, hud, time, this.Voice);
        this.Automation = new PlayerTradeCaptureAutomation(session, hud, options.PlayerTradeAuto, time);
    }

    /// <summary>Raised for the trade moments the scene voices (ADR-059 D10; wired to the audio when it is on).</summary>
    public event Action<PlayerTradeSfxCue>? SfxCue;

    /// <summary>Gets the requests and their cards.</summary>
    public TradeRequests Requests { get; }

    /// <summary>Gets what drives the trade UI for a screenshot.</summary>
    public PlayerTradeCaptureAutomation Automation { get; }

    /// <summary>Mirrors the trade and the requests into the HUD once a frame.</summary>
    /// <param name="frame">Frame counter (the screenshot automation).</param>
    public void Sync(int frame)
    {
        PlayerTradeView? active = this.Mirror();
        this.Requests.Sync(active);
        this.Automation.Step(frame, active);
    }

    /// <summary>Handles the mouse in the open trade window, once a frame.</summary>
    public void HandleWindowInput(in DesktopInputFrame input, int width, int height)
    {
        if (_hud.PlayerTradeWindow.Content is PlayerTradeView trade && _hand.Handle(trade, in input, width, height))
        {
            _shown = false;
        }
    }

    private PlayerTradeView? Mirror()
    {
        IPlayerTradeSession trade = _session.PlayerTrade;
        HudUiState state = _hud.State;

        // A window the HUD closed (Esc, another window) cancels the trade.
        PlayerTradeView? active = trade.Active;
        if (_shown && _hud.PlayerTradeWindow.Content is null && active is { IsWindowOpen: true })
        {
            _ = trade.TrySend(active, PlayerTradeAction.Cancel);
            active = null;
        }

        if (active is { IsWindowOpen: true })
        {
            if (_hud.PlayerTradeWindow.Content is null && state.Windows.HasOpen)
            {
                state.Windows.CloseAll();
            }

            _hud.PlayerTradeWindow.Show(active);
            _hand.Watch(active);
        }
        else
        {
            _hud.PlayerTradeWindow.Show(null);
        }

        _shown = _hud.PlayerTradeWindow.Content is not null;
        return active;
    }

    private void Voice(PlayerTradeSfxCue cue) => this.SfxCue?.Invoke(cue);
}
