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
using Carbon.Desktop.Gameplay.Rifts;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Gameplay.Targeting;
using Carbon.Desktop.Gameplay.Trade;
using Carbon.Desktop.Gameplay.Treasure;
using Carbon.Desktop.Hud;

namespace Carbon.Desktop.Scenes.InWorld;

/// <summary>
/// Keeps the HUD's windows and the features between players in step with the session, once a frame and in one order, and
/// drives their capture automations.
/// </summary>
internal sealed class WindowSync
{
    private readonly IWorldSession _session;
    private readonly HudOverlayRenderer _hud;
    private readonly TradeAutomation _trade;
    private readonly FurnaceAutomation _furnace;
    private readonly NearbyStorage _storage;
    private readonly MailAutomation _mail;
    private readonly PlayerTradeCaptureAutomation _playerTrade;
    private readonly RiftAutomation _rift;
    private readonly RepairAutomation _repair;

    public WindowSync(IWorldSession session, HudOverlayRenderer hud, DesktopOptions options, Action<PlayerTradeSfxCue> tradeCue)
    {
        _session = session;
        _hud = hud;
        this.Traders = new TraderSearch(session);
        _repair = new RepairAutomation(session, hud.RepairWindow, options);
        _furnace = new FurnaceAutomation(session, options);
        _storage = new NearbyStorage(session, hud);
        _mail = new MailAutomation(session, hud.MailWindow, options);
        this.TradeRequests = new TradeRequests(session, hud, TimeProvider.System, tradeCue);
        _playerTrade = new PlayerTradeCaptureAutomation(session, hud, options.PlayerTradeAuto, TimeProvider.System);
        this.TargetFrame = new PlayerTargetFrame(session, hud);
        this.Duels = new DuelInteraction(session, hud, options);
        this.GuildWars = new GuildWarInteraction(session, hud, options);
        this.Party = new PartyInteraction(session, hud, options);
        _rift = new RiftAutomation(session, hud, options);
        _trade = new TradeAutomation(session, hud.TradeWindow, this.Traders, options);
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
        _trade.Step(frame);
        this.StepFurnace(frame, dt);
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
        _mail.Automate(frame);
        if (!state.IsSingleplayer)
        {
            this.TargetFrame.Prune();
            _hud.PlayerTradeWindow.Sync(_session, dt);
            this.TradeRequests.Sync(_hud.PlayerTradeWindow.Held);
            _playerTrade.Step(frame, _hud.PlayerTradeWindow.Held);
            this.Duels.Sync(frame);
            this.GuildWars.Sync(frame);
            this.Party.Sync(frame);
            _rift.Step(frame);
        }

        _repair.Step(frame);
        _hud.RepairWindow.Sync(_session, dt);
    }

    /// <summary>Tells the server what the furnace window did.</summary>
    public void StepFurnace(int frame, float dt)
    {
        _hud.FurnaceWindow.Sync(_session, dt);
        _furnace.Step(frame);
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

    /// <summary>Gets whether a capture still waits for one of the automations.</summary>
    public bool IsCaptureWaiting(int frame) =>
        _trade.IsCaptureWaiting(frame) || _repair.IsCaptureWaiting(frame) ||
        _furnace.IsCaptureWaiting(frame) || _playerTrade.IsCaptureWaiting(frame) ||
        this.Duels.IsCaptureWaiting(frame) || this.GuildWars.IsCaptureWaiting(frame) ||
        this.Party.IsCaptureWaiting(frame) || _rift.IsCaptureWaiting(frame) ||
        _mail.IsCaptureWaiting(frame);
}
