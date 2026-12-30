// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Exchange;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Economy.Trading;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Gameplay.PlayerTrade;

/// <summary>
/// Drives the trade UI for a screenshot (<c>CARBON_PLAYER_TRADE</c>): real requests only, at most one every 30 frames (10
/// in an open trade).
/// </summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD that draws the trade UI.</param>
/// <param name="mode">What is to be on screen, or <see langword="null"/> for no automation.</param>
/// <param name="clock">Client clock.</param>
internal sealed class PlayerTradeCaptureAutomation(IWorldSession session, HudOverlayRenderer hud, string? mode, TimeProvider clock)
{
    private const int LinesOffered = 3;

    private readonly TradeOfferDraft _draft = new();
    private uint _offeredSession;
    private int _nextFrame;

    /// <summary>
    /// Gets whether what <paramref name="mode"/> names is on screen: a targeted player (<c>target</c>), also with their
    /// request (<c>invite</c>), or both offers in a locked trade (<c>accept</c>). Other modes name nothing.
    /// </summary>
    public static bool IsSceneShown(string? mode, HudUiState state, IPlayerTradeSession trade) => mode switch
    {
        "target" => state.PlayerTargets.Count > 0,
        "invite" => state.PlayerTargets.Count > 0 && state.TradeInvites.Count > 0,
        "accept" => trade.Active is { Phase: PlayerTradePhase.Locked, TheirLines.Count: > 0 },
        _ => true,
    };

    /// <summary>Gets whether a screenshot should wait for the trade UI (up to frame 1500).</summary>
    public bool IsCaptureWaiting(int frame) => frame < 1500 && !IsSceneShown(mode, hud.State, session.PlayerTrade);

    /// <summary>Does the next step towards the scene.</summary>
    /// <param name="frame">Frame counter.</param>
    /// <param name="active">The trade or request the server holds.</param>
    public void Step(int frame, PlayerTradeView? active)
    {
        if (mode is null || frame < 30 || frame < _nextFrame || !session.IsReady)
        {
            return;
        }

        _nextFrame = frame + (active is { IsWindowOpen: true } ? 10 : 30);
        if (this.TryFindNearestPlayer(out ulong nearest) && !hud.State.PlayerTargets.Contains(nearest))
        {
            hud.State.FocusPlayerTarget(nearest);
        }

        if (active is { IsWindowOpen: true } open && mode is "request" or "accept")
        {
            this.Trade(open);
            return;
        }

        if (mode == "accept" && TradeRequests.FirstLive(session.PlayerTrade.Invites, clock.GetUtcNow()) is { } invite)
        {
            _ = session.PlayerTrade.TryRespond(invite.RequesterNetworkId, accept: true);
        }
        else if (mode == "request" && active is null && nearest != 0UL && frame % 180 < 30)
        {
            _ = session.PlayerTrade.TryRequest(nearest);
        }
    }

    // Once a trade: the first stacks of the bag and some gold, then the lock.
    private void Trade(PlayerTradeView open)
    {
        if (open.SessionId != _offeredSession)
        {
            _offeredSession = open.SessionId;
            Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
            session.CopyInventorySlots(bag);
            _ = _draft.Start(bag, session.LocalPlayerGold, 0L, []);
            for (int i = 0; i < PlayerInventoryLayout.BagLimit && _draft.Lines.Length < LinesOffered; i++)
            {
                _ = _draft.TryPut(i, int.MaxValue);
            }

            _ = _draft.TryAddGold(250L);
            _ = session.PlayerTrade.TrySetOffer(open, _draft.Gold, _draft.Lines);
        }
        else if (!open.MyLocked && (open.MyLines.Count > 0 || open.MyGold > 0))
        {
            _ = session.PlayerTrade.TryLock(open);
        }
    }

    private bool TryFindNearestPlayer(out ulong networkId)
    {
        networkId = 0UL;
        float best = float.MaxValue;
        Vector2 me = session.LocalPlayerInterpolatedPosition;
        IReadOnlyList<RemoteEntityView> remotes = session.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            float d = Vector2.DistanceSquared(me, remotes[i].Position);
            if (remotes[i].Kind == EntityKind.Player && d < best)
            {
                best = d;
                networkId = remotes[i].NetworkId;
            }
        }

        return networkId != 0UL;
    }
}
