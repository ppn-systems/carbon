// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Gameplay.Automation;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.GuildWars;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Gameplay.Targeting;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Gameplay.Treasure;
using Carbon.Desktop.Hud;

namespace Carbon.Desktop.Scenes.InWorld;

/// <summary>
/// Keeps the HUD's windows and the features between players in step with the session, once a frame and in one order, and
/// steps the previews a capture asks for.
/// </summary>
internal sealed class WindowSync
{
    private readonly IWorldSession _session;
    private readonly HudOverlayRenderer _hud;
    private readonly NearbyStorage _storage;
    private readonly SceneAutomation _automation;

    public WindowSync(IWorldSession session, HudOverlayRenderer hud, DesktopOptions options, Action<PlayerTradeSfxCue> tradeCue)
    {
        _session = session;
        _hud = hud;
        this.Traders = new TraderSearch(session);
        _storage = new NearbyStorage(session, hud);
        this.TradeRequests = new TradeRequests(session, hud, TimeProvider.System, tradeCue);
        this.TargetFrame = new PlayerTargetFrame(session, hud);
        this.Duels = new DuelInteraction(session, hud, options);
        this.GuildWars = new GuildWarInteraction(session, hud, options);
        this.Party = new PartyInteraction(session, hud, options);
        _automation = new SceneAutomation(session, hud, this.Traders, options);
    }

    /// <summary>Gets the search for a trader in reach.</summary>
    public TraderSearch Traders { get; }

    public TradeRequests TradeRequests { get; }

    public PlayerTargetFrame TargetFrame { get; }

    public DuelInteraction Duels { get; }

    public GuildWarInteraction GuildWars { get; }

    public PartyInteraction Party { get; }

    /// <summary>Gets the hunt whose give-up question the HUD shows.</summary>
    public TreasureInteraction Treasure { get; } = new();

    /// <summary>Brings every window up to date; the windows that only a server has wait in singleplayer.</summary>
    public void Step(int frame, float dt)
    {
        HudUiState state = _hud.State;
        _hud.TradeWindow.Sync(_session, dt);
        _hud.FurnaceWindow.Sync(_session, dt);
        _storage.Sync();
        _hud.ChestWindow.Sync(_session, dt);
        if (!state.IsSingleplayer)
        {
            _hud.GuildVaultWindow.Sync(_session, dt);
            _hud.AuctionWindow.Sync(_session, dt);
        }

        state.TreasureConfirmingGiveUp = this.Treasure.IsConfirmingGiveUp(state.FrameTime);
        _hud.BountyBoardWindow.Sync(_session, dt);
        _hud.MailWindow.Sync(_session, dt);
        if (!state.IsSingleplayer)
        {
            this.TargetFrame.Prune();
            _hud.PlayerTradeWindow.Sync(_session, dt);
            this.TradeRequests.Sync(_hud.PlayerTradeWindow.Held);
            this.Duels.Sync(frame);
            this.GuildWars.Sync(frame);
            this.Party.Sync(frame);
        }

        _automation.Step(frame);
        _hud.RepairWindow.Sync(_session, dt);
    }

    /// <summary>Keeps the offers that can be answered for this player meanwhile: their buttons go with them.</summary>
    public void StepOffers(int frame)
    {
        if (!_hud.State.IsSingleplayer)
        {
            this.GuildWars.Sync(frame);
            this.Party.Sync(frame);
        }
    }

    /// <summary>Gets whether a capture still waits for one of the previews.</summary>
    public bool IsCaptureWaiting(int frame) =>
        _automation.IsCaptureWaiting(frame) || this.Duels.IsCaptureWaiting(frame) ||
        this.GuildWars.IsCaptureWaiting(frame) || this.Party.IsCaptureWaiting(frame);
}
