// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.GuildWars;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Gameplay.PlayerTrade;
using Carbon.Desktop.Gameplay.Targeting;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Scenes.InWorld;

/// <summary>The features between players: what builds them, and the order they take a frame in.</summary>
internal sealed class PlayerFeatures
{
    private readonly IWorldSession _session;
    private readonly HudOverlayRenderer _hud;

    public PlayerFeatures(IWorldSession session, HudOverlayRenderer hud, AutomationOptions options, Action<PlayerTradeSfxCue> tradeCue)
    {
        _session = session;
        _hud = hud;
        this.TradeRequests = new TradeRequests(session.PlayerTrade, hud, TimeProvider.System, tradeCue);
        this.TargetFrame = new PlayerTargetFrame(session, session.Duels, session.Parties, session.PlayerTrade, session.Social, hud);
        this.Duels = new DuelInteraction(session, session.Duels, hud, options);
        this.GuildWars = new GuildWarInteraction(session, session.GuildWars, hud, options);
        this.Party = new PartyInteraction(session, session.Parties, session.Chat, hud, options);
    }

    public TradeRequests TradeRequests { get; }

    public PlayerTargetFrame TargetFrame { get; }

    public DuelInteraction Duels { get; }

    public GuildWarInteraction GuildWars { get; }

    public PartyInteraction Party { get; }

    /// <summary>Brings the features up to date; only a server has them.</summary>
    public void Step(int frame, float dt)
    {
        this.TargetFrame.Prune();
        _hud.PlayerTradeWindow.Sync(_session, dt);
        this.TradeRequests.Sync(_hud.PlayerTradeWindow.Held);
        this.Duels.Sync(frame);
        this.GuildWars.Sync(frame);
        this.Party.Sync(frame);
    }

    /// <summary>Keeps the offers that can be answered for this player meanwhile: their buttons go with them.</summary>
    public void StepOffers(int frame)
    {
        if (!_hud.State.IsAlone)
        {
            this.GuildWars.Sync(frame);
            this.Party.Sync(frame);
        }
    }

    /// <summary>Gets whether a capture still waits for one of the features.</summary>
    public bool IsCaptureWaiting(int frame) =>
        this.Duels.IsCaptureWaiting(frame) || this.GuildWars.IsCaptureWaiting(frame) || this.Party.IsCaptureWaiting(frame);
}
