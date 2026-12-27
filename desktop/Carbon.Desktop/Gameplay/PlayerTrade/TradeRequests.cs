// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Invitations;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.PlayerTrade;

/// <summary>
/// The trade requests, one's own and the others': their cards, the chat lines that lose their buttons, the sounds, and what
/// is said when a trade or a request ends.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD that draws the cards.</param>
/// <param name="clock">Client clock.</param>
/// <param name="voice">Plays a moment of the trade.</param>
internal sealed class TradeRequests(IWorldSession session, HudOverlayRenderer hud, TimeProvider clock, Action<PlayerTradeSfxCue> voice)
{
    private IReadOnlyList<PlayerTradeInviteView> _invites = [];
    private PlayerTradeView? _ownRequest;
    private DateTimeOffset _ownRequestSince;
    private DateTimeOffset _lastEndSeen;
    private ulong _lastInviteFrom;

    /// <summary>Gets the oldest request that has not run out.</summary>
    public static PlayerTradeInviteView? FirstLive(IReadOnlyList<PlayerTradeInviteView> invites, DateTimeOffset now)
    {
        for (int i = 0; i < invites.Count; i++)
        {
            if (invites[i].ExpiresAt > now)
            {
                return invites[i];
            }
        }

        return null;
    }

    /// <summary>Gets the localization key of a trade's end.</summary>
    /// <param name="result">How it ended.</param>
    /// <returns>The key.</returns>
    public static string ResultKey(PlayerTradeResult result) => result switch
    {
        PlayerTradeResult.Completed => "player_trade.result.completed",
        PlayerTradeResult.Cancelled => "player_trade.result.cancelled",
        PlayerTradeResult.Declined => "player_trade.result.declined",
        PlayerTradeResult.TimedOut => "player_trade.result.timed_out",
        PlayerTradeResult.TooFar => "player_trade.result.too_far",
        PlayerTradeResult.Busy => "player_trade.result.busy",
        PlayerTradeResult.InCombat => "player_trade.result.in_combat",
        PlayerTradeResult.RateLimited => "player_trade.result.rate_limited",
        PlayerTradeResult.Cooldown => "player_trade.result.cooldown",
        PlayerTradeResult.NoSpace => "player_trade.result.no_space",
        PlayerTradeResult.OfferChanged => "player_trade.result.offer_changed",
        PlayerTradeResult.GoldLimit => "player_trade.result.gold_limit",
        PlayerTradeResult.Disconnected => "player_trade.result.disconnected",
        PlayerTradeResult.NotFound => "player_trade.result.not_found",
        PlayerTradeResult.Invalid => "player_trade.result.invalid",
        PlayerTradeResult.None or _ => "player_trade.result.invalid",
    };

    /// <summary>Mirrors the requests into the HUD once a frame, and says what ended.</summary>
    /// <param name="active">The trade or request the server holds.</param>
    public void Sync(PlayerTradeView? active)
    {
        IPlayerTradeSession trade = session.PlayerTrade;
        DateTimeOffset now = clock.GetUtcNow();
        this.CloseSettledOffers(trade.Invites);
        hud.State.TradeInvites = trade.Invites;
        hud.State.TradeRequest = this.OwnRequest(active, now);
        ulong inviteFrom = FirstLive(trade.Invites, now)?.RequesterNetworkId ?? 0UL;
        if (inviteFrom != 0UL && inviteFrom != _lastInviteFrom)
        {
            voice(PlayerTradeSfxCue.Invite);
        }

        _lastInviteFrom = inviteFrom;
        this.SayTheEnd(trade.LastEnd);
    }

    /// <summary>Handles a click on a trade invitation's card.</summary>
    /// <returns><see langword="true"/> when the click was used here.</returns>
    public bool HandleCard(in DesktopInputFrame input, int width, int height)
    {
        if (!input.LeftClickPressed)
        {
            return false;
        }

        (Vector2 mouse, int canvasWidth, _) = CanvasPointer.Of(hud, input.MouseScreenPosition, width, height);
        InvitationHit hit = hud.State.Invitations.HitTest(mouse, canvasWidth, out Invitation invitation);
        if (hit == InvitationHit.None || invitation.Kind != InvitationKind.Trade)
        {
            return false;
        }

        IPlayerTradeSession trade = session.PlayerTrade;
        if (invitation.IsOwn)
        {
            // One's own card only takes back the request it was made from. It never answers for the partner: a request
            // that ended since the card was drawn needs nothing.
            if (hit == InvitationHit.Dismiss && _ownRequest is { } asked)
            {
                _ = trade.TrySend(asked, PlayerTradeAction.Cancel);
            }
        }
        else if (hit is InvitationHit.Accept or InvitationHit.Dismiss)
        {
            _ = trade.TryRespond(invitation.Key, hit == InvitationHit.Accept);
        }

        return true;
    }

    private void SayTheEnd((PlayerTradeResult Result, DateTimeOffset At) end)
    {
        if (end.At == _lastEndSeen || end.At == default)
        {
            return;
        }

        _lastEndSeen = end.At;
        if (end.Result != PlayerTradeResult.None)
        {
            bool done = end.Result == PlayerTradeResult.Completed;
            hud.Toasts.Push(GameText.Get(ResultKey(end.Result)), done ? NoticeTone.Success : NoticeTone.Warning);
            voice(done ? PlayerTradeSfxCue.Completed : PlayerTradeSfxCue.Ended);
        }
    }

    // The server tells only the requester that the request waits, with no time: it is counted from the first sight of it.
    private Invitation? OwnRequest(PlayerTradeView? active, DateTimeOffset now)
    {
        if (active is not { Phase: PlayerTradePhase.Requested })
        {
            _ownRequest = null;
            return null;
        }

        if (_ownRequest?.SessionId != active.SessionId)
        {
            _ownRequestSince = now;
        }

        _ownRequest = active;
        return new Invitation(
            InvitationKind.Trade,
            active.PartnerNetworkId,
            active.PartnerName,
            IsOwn: true,
            _ownRequestSince,
            _ownRequestSince.AddSeconds(OfferLifetimes.TradeSeconds));
    }

    // A request that left the list was answered, refused, run out or taken back: its chat line loses its buttons.
    private void CloseSettledOffers(IReadOnlyList<PlayerTradeInviteView> invites)
    {
        if (ReferenceEquals(invites, _invites))
        {
            return;
        }

        for (int i = 0; i < _invites.Count; i++)
        {
            if (!IsFrom(invites, _invites[i].RequesterNetworkId))
            {
                hud.State.Chat.Offers.CloseAll(SystemNoticeKind.TradeInvite, _invites[i].RequesterName);
            }
        }

        _invites = invites;
    }

    private static bool IsFrom(IReadOnlyList<PlayerTradeInviteView> invites, ulong requesterNetworkId)
    {
        for (int i = 0; i < invites.Count; i++)
        {
            if (invites[i].RequesterNetworkId == requesterNetworkId)
            {
                return true;
            }
        }

        return false;
    }
}
