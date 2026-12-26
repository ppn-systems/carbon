// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Input;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Invitations;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Economy.Trading;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Targeting;

namespace Carbon.Desktop.Gameplay.PlayerTrade;

/// <summary>
/// The scene's side of player-to-player trade (ADR-059): mirrors the server's trade and the waiting request into the HUD,
/// turns clicks on the request notice and the player target frame into requests and answers, and clicks in the trade
/// window into offers and button presses. Closing the window cancels the trade. Every request is checked again by the
/// server; the window always shows the server's state.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD that draws the trade UI.</param>
/// <param name="options">Desktop options (the screenshot tool's <c>CARBON_PLAYER_TRADE</c>).</param>
/// <param name="clock">Client clock.</param>
internal sealed class PlayerTradeInteraction(IWorldSession session, HudOverlayRenderer hud, DesktopOptions options, TimeProvider? clock = null)
{
    // An offer the server never answers (dropped by its rate limit) is given up after this long.
    private static readonly TimeSpan s_offerPatience = TimeSpan.FromSeconds(3);

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly DesktopOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly RemoteEntityView[] _targets = new RemoteEntityView[PlayerTargetWidget.MaxTargets];
    private DateTimeOffset _lastEndSeen;
    private ulong _lastInviteFrom;
    private IReadOnlyList<PlayerTradeInviteView> _invites = [];
    private bool _shown;
    private uint _autoOfferedSession;
    private int _nextAutoFrame;

    private readonly LockPause _lockPause = new(clock ?? TimeProvider.System);

    // The offer sent and not yet pushed back: the next click builds on it, not on what the window still shows.
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly PlayerTradeLine[] _sentLines = new PlayerTradeLine[TradeAgreement.MaxLines];
    private int _sentCount;
    private long _sentGold;
    private long _sentAt;
    private PlayerTradeView? _sentOver;
    private PlayerTradeView? _ownRequest;
    private uint _requestSeen;
    private DateTimeOffset _requestSince;

    /// <summary>Raised for the trade moments the scene voices (ADR-059 D10; wired to the audio when it is on).</summary>
    public event Action<PlayerTradeSfxCue>? SfxCue;

    /// <summary>Gets whether a screenshot should wait for the trade UI the <c>CARBON_PLAYER_TRADE</c> mode drives.</summary>
    /// <param name="frame">Frame counter.</param>
    /// <returns><see langword="true"/> while the capture should wait (up to frame 1500).</returns>
    public bool IsCaptureWaiting(int frame) => frame < 1500 && !IsSceneShown(_options.PlayerTradeAuto, _hud.State, _session.PlayerTrade);

    /// <summary>
    /// Gets whether what <paramref name="mode"/> names is on screen: a targeted player (<c>target</c>), also with their
    /// request (<c>invite</c>), or both offers in a locked trade (<c>accept</c>). Other modes name nothing.
    /// </summary>
    internal static bool IsSceneShown(string? mode, HudUiState state, IPlayerTradeSession trade) => mode switch
    {
        "target" => state.PlayerTargets.Count > 0,
        "invite" => state.PlayerTargets.Count > 0 && state.TradeInvites.Count > 0,
        "accept" => trade.Active is { Phase: PlayerTradePhase.Locked, TheirLines.Count: > 0 },
        _ => true,
    };

    /// <summary>Mirrors the trade and the waiting request into the HUD once a frame.</summary>
    /// <param name="frame">Frame counter (the screenshot automation).</param>
    public void Sync(int frame)
    {
        IPlayerTradeSession trade = _session.PlayerTrade;
        HudUiState state = _hud.State;
        DateTimeOffset now = _clock.GetUtcNow();

        // A window the HUD closed (Esc, another window) cancels the trade.
        PlayerTradeView? active = trade.Active;
        if (_shown && state.PlayerTrade is null && active is { IsWindowOpen: true })
        {
            _ = trade.TrySend(active, PlayerTradeAction.Cancel);
            active = null;
        }

        if (active is { IsWindowOpen: true })
        {
            if (state.PlayerTrade is null && state.HasActiveModal)
            {
                state.CloseAllModals();
            }

            state.PlayerTrade = active;
            _lockPause.Watch(active);
        }
        else
        {
            state.PlayerTrade = null;
        }

        _shown = state.PlayerTrade is not null;
        this.CloseSettledOffers(trade.Invites);
        state.TradeInvites = trade.Invites;
        state.TradeRequest = this.OwnRequest(active, now);
        ulong inviteFrom = FirstLive(trade.Invites, now)?.RequesterNetworkId ?? 0UL;
        if (inviteFrom != 0UL && inviteFrom != _lastInviteFrom)
        {
            this.SfxCue?.Invoke(PlayerTradeSfxCue.Invite);
        }

        _lastInviteFrom = inviteFrom;

        (PlayerTradeResult result, DateTimeOffset at) = trade.LastEnd;
        if (at != _lastEndSeen && at != default)
        {
            _lastEndSeen = at;
            if (result != PlayerTradeResult.None)
            {
                _hud.PushNotification(GameText.Get(ResultKey(result)), result == PlayerTradeResult.Completed ? NoticeTone.Success : NoticeTone.Warning);
                this.SfxCue?.Invoke(result == PlayerTradeResult.Completed ? PlayerTradeSfxCue.Completed : PlayerTradeSfxCue.Ended);
            }
        }

        this.PruneTargets();
        this.Automate(frame, active);
    }

    /// <summary>Handles a click on a trade invitation's card or the player target frame (no window open).</summary>
    /// <param name="input">This frame's input.</param>
    /// <param name="width">Window width.</param>
    /// <param name="height">Window height.</param>
    /// <returns><see langword="true"/> when the click was used here.</returns>
    public bool HandleHudClick(in DesktopInputFrame input, int width, int height)
    {
        if (!input.LeftClickPressed)
        {
            return false;
        }

        (Vector2 mouse, int canvasWidth, _) = CanvasPointer.Of(_hud, input.MouseScreenPosition, width, height);
        HudUiState state = _hud.State;
        InvitationHit hit = state.Invitations.HitTest(mouse, canvasWidth, out Invitation invitation);
        if (hit != InvitationHit.None && invitation.Kind == InvitationKind.Trade)
        {
            this.AnswerCard(hit, in invitation);
            return true;
        }

        int count = PlayerTargetWidget.Resolve(_session, state.PlayerTargets, _targets);
        if (count == 0)
        {
            return false;
        }

        if (PlayerTargetWidget.IconRect(0, _hud.LeftColumn.TargetTop).Contains(mouse))
        {
            if (_session.PlayerTrade.TryRequest(_targets[0].NetworkId))
            {
                _hud.PushNotification(GameText.Get("player_trade.request_sent"));
            }

            return true;
        }

        for (int i = 1; i < PlayerTargetWidget.Icons.Length; i++)
        {
            if (!PlayerTargetWidget.IconRect(i, _hud.LeftColumn.TargetTop).Contains(mouse))
            {
                continue;
            }

            // ADR-060: Whisper opens the chat line, Add friend and Invite to guild go to the server, which answers in chat.
            string name = _targets[0].Name ?? string.Empty;
            if (name.Length > 0 && PlayerTargetWidget.IsEnabled(state.PlayerTargetActions, i))
            {
                PlayerTradeGlyph glyph = PlayerTargetWidget.Icons[i];
                if (glyph == PlayerTradeGlyph.Whisper)
                {
                    state.Chat.BeginWhisper(name);
                }
                else if (glyph == PlayerTradeGlyph.Friend)
                {
                    _ = _session.Social.TryFriend(FriendAction.Request, name);
                }
                else if (glyph == PlayerTradeGlyph.Guild)
                {
                    _ = _session.Social.TryGuild(GuildAction.Invite, name);
                }
                else if (glyph == PlayerTradeGlyph.Party)
                {
                    _ = _session.Parties.TrySend(PartyAction.Invite, name);
                }
                else if (glyph == PlayerTradeGlyph.Duel && _session.Duels.TrySend(DuelAction.Invite, _targets[0].NetworkId))
                {
                    _hud.PushNotification(GameText.Get("duel.invite_sent"));
                }
            }

            return true;
        }

        for (int i = 1; i < count; i++)
        {
            if (PlayerTargetWidget.RowRect(i - 1, _hud.LeftColumn.TargetTop).Contains(mouse))
            {
                state.FocusPlayerTarget(_targets[i].NetworkId);
                return true;
            }
        }

        if (PlayerTargetWidget.CardRect(_hud.LeftColumn.TargetTop).Contains(mouse))
        {
            state.CyclePlayerTarget();
            return true;
        }

        return false;
    }

    /// <summary>Handles the mouse in the open trade window, once a frame.</summary>
    /// <param name="input">This frame's input.</param>
    /// <param name="width">Window width.</param>
    /// <param name="height">Window height.</param>
    public void HandleWindowInput(in DesktopInputFrame input, int width, int height)
    {
        if (_hud.State.PlayerTrade is not PlayerTradeView current || !(input.LeftClickPressed || input.RightClickPressed))
        {
            return;
        }

        // A press is aimed at the picture: it names the trade the window drew, not one that came in since.
        PlayerTradeView trade = _hud.PlayerTradeWindow.Drawn is { } drawn && drawn.SessionId == current.SessionId ? drawn : current;

        bool right = input.RightClickPressed && !input.LeftClickPressed;
        (Vector2 mouse, int canvasWidth, int canvasHeight) = CanvasPointer.Of(_hud, input.MouseScreenPosition, width, height);
        PlayerTradeTarget target = PlayerTradeLayout.For(canvasWidth, canvasHeight).HitTest(mouse, out int index);
        IPlayerTradeSession session = _session.PlayerTrade;
        switch (target)
        {
            case PlayerTradeTarget.Cancel when !right:
                _ = session.TrySend(trade, PlayerTradeAction.Cancel);
                _hud.State.PlayerTrade = null;
                _shown = false;
                return;
            case PlayerTradeTarget.Lock when !right && _lockPause.TakesPress():
                _ = session.TrySend(trade, trade.MyLocked ? PlayerTradeAction.Unlock : PlayerTradeAction.Lock);
                this.SfxCue?.Invoke(PlayerTradeSfxCue.Button);
                return;
            case PlayerTradeTarget.Confirm when !right && trade.CanConfirm(_hud.State.FrameTime):
                _ = session.TrySend(trade, PlayerTradeAction.Confirm);
                this.SfxCue?.Invoke(PlayerTradeSfxCue.Button);
                return;
            case PlayerTradeTarget.Bag when !trade.MyLocked:
                this.OfferFromBag(trade, index, right ? 1 : int.MaxValue);
                return;
            case PlayerTradeTarget.MyOffer when !trade.MyLocked && index < trade.MyLines.Count:
                this.TakeBack(trade, index, right ? 1 : int.MaxValue);
                return;
            case PlayerTradeTarget.GoldChip when !trade.MyLocked:
                this.ChangeGold(trade, index, right);
                return;
            case PlayerTradeTarget.None:
            case PlayerTradeTarget.TheirOffer:
            case PlayerTradeTarget.Cancel:
            case PlayerTradeTarget.Lock:
            case PlayerTradeTarget.Confirm:
            case PlayerTradeTarget.Bag:
            case PlayerTradeTarget.MyOffer:
            case PlayerTradeTarget.GoldChip:
            default:
                return;
        }
    }

    /// <summary>Puts <paramref name="units"/> more of bag slot <paramref name="bagSlot"/> into the offer (capped at the stack).</summary>
    private void OfferFromBag(PlayerTradeView trade, int bagSlot, int units)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        _session.CopyInventorySlots(bag);
        if ((uint)bagSlot >= PlayerInventoryLayout.BagLimit || bag[bagSlot].IsEmpty)
        {
            return;
        }

        PlayerTradeLine[] lines = new PlayerTradeLine[TradeAgreement.MaxLines];
        int count = this.CopyOffer(trade, lines, out long gold);
        int at = IndexOf(lines.AsSpan(0, count), bagSlot);
        if (at < 0)
        {
            if (count >= lines.Length)
            {
                return;
            }

            at = count++;
            lines[at] = new PlayerTradeLine((ushort)bagSlot, new ItemSlot(bag[bagSlot].ItemId, 0));
        }

        int held = lines[at].Item.Quantity;
        int quantity = (int)Math.Min((long)held + units, bag[bagSlot].Quantity);
        if (quantity == held)
        {
            return;
        }

        lines[at] = lines[at] with { Item = lines[at].Item with { Quantity = Math.Min(quantity, ushort.MaxValue) } };
        this.Offer(trade, gold, lines.AsSpan(0, count));
    }

    /// <summary>Takes <paramref name="units"/> of offer line <paramref name="line"/> back (the whole line when it empties).</summary>
    private void TakeBack(PlayerTradeView trade, int line, int units)
    {
        PlayerTradeLine[] lines = new PlayerTradeLine[TradeAgreement.MaxLines];
        int count = this.CopyOffer(trade, lines, out long gold);

        // The click names a line of the window; the offer on its way may already have moved or dropped it.
        line = IndexOf(lines.AsSpan(0, count), trade.MyLines[line].BagSlot);
        if (line < 0)
        {
            return;
        }

        int left = lines[line].Item.Quantity - Math.Min(units, lines[line].Item.Quantity);
        if (left > 0)
        {
            lines[line] = lines[line] with { Item = lines[line].Item with { Quantity = left } };
        }
        else
        {
            for (int i = line; i < count - 1; i++)
            {
                lines[i] = lines[i + 1];
            }

            count--;
        }

        this.Offer(trade, gold, lines.AsSpan(0, count));
    }

    private void ChangeGold(PlayerTradeView trade, int chip, bool subtract)
    {
        PlayerTradeLine[] lines = new PlayerTradeLine[TradeAgreement.MaxLines];
        int count = this.CopyOffer(trade, lines, out long offered);
        ReadOnlySpan<long> steps = PlayerTradeLayout.GoldSteps;
        long gold = chip >= steps.Length ? 0L : offered + (subtract ? -steps[chip] : steps[chip]);
        gold = Math.Clamp(gold, 0L, Math.Max(0L, _session.LocalPlayerGold));
        if (gold != offered)
        {
            this.Offer(trade, gold, lines.AsSpan(0, count));
        }
    }

    // The offer as it will be once the server has taken everything sent so far.
    private int CopyOffer(PlayerTradeView trade, Span<PlayerTradeLine> lines, out long gold)
    {
        if (_sentOver is not null && this.IsSentSettled(trade))
        {
            _sentOver = null;
        }

        if (_sentOver is null)
        {
            gold = trade.MyGold;
            return CopyLines(trade, lines);
        }

        gold = _sentGold;
        _sentLines.AsSpan(0, _sentCount).CopyTo(lines);
        return _sentCount;
    }

    // Settled: another trade, a refusal, the offer pushed back, or no answer at all.
    private bool IsSentSettled(PlayerTradeView trade)
    {
        if (trade.SessionId != _sentOver!.SessionId || _clock.GetElapsedTime(_sentAt) > s_offerPatience)
        {
            return true;
        }

        if (ReferenceEquals(trade, _sentOver))
        {
            return false;
        }

        if (trade.Refusal != PlayerTradeResult.None)
        {
            return true;
        }

        if (trade.MyGold != _sentGold || trade.MyLines.Count != _sentCount)
        {
            return false;
        }

        // Slot, item and units: the pushed item lacks the instance id and freshness of the one in the bag.
        for (int i = 0; i < _sentCount; i++)
        {
            PlayerTradeLine pushed = trade.MyLines[i];
            PlayerTradeLine sent = _sentLines[i];
            if (pushed.BagSlot != sent.BagSlot || pushed.Item.ItemId != sent.Item.ItemId || pushed.Item.Quantity != sent.Item.Quantity)
            {
                return false;
            }
        }

        return true;
    }

    private void Offer(PlayerTradeView trade, long gold, ReadOnlySpan<PlayerTradeLine> lines)
    {
        if (!_session.PlayerTrade.TrySetOffer(trade, gold, lines))
        {
            return;
        }

        lines.CopyTo(_sentLines);
        _sentCount = lines.Length;
        _sentGold = gold;
        _sentAt = _clock.GetTimestamp();
        _sentOver = trade;
    }

    private static int CopyLines(PlayerTradeView trade, Span<PlayerTradeLine> lines)
    {
        int count = Math.Min(trade.MyLines.Count, lines.Length);
        for (int i = 0; i < count; i++)
        {
            lines[i] = trade.MyLines[i];
        }

        return count;
    }

    private static int IndexOf(ReadOnlySpan<PlayerTradeLine> lines, int bagSlot)
    {
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].BagSlot == bagSlot)
            {
                return i;
            }
        }

        return -1;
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
                _hud.State.Chat.Offers.CloseAll(SystemNoticeKind.TradeInvite, _invites[i].RequesterName);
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

    private static PlayerTradeInviteView? FirstLive(IReadOnlyList<PlayerTradeInviteView> invites, DateTimeOffset now)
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
    internal static string ResultKey(PlayerTradeResult result) => result switch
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

    // Drops targets that left view (they are listed again when clicked).
    private void PruneTargets()
    {
        List<ulong> targets = _hud.State.PlayerTargets;
        if (targets.Count == 0)
        {
            return;
        }

        IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
        for (int t = targets.Count - 1; t >= 0; t--)
        {
            bool seen = false;
            for (int i = 0; i < remotes.Count && !seen; i++)
            {
                seen = remotes[i].NetworkId == targets[t] && remotes[i].Kind == EntityKind.Player;
            }

            if (!seen)
            {
                targets.RemoveAt(t);
            }
        }
    }

    // Screenshot automation (CARBON_PLAYER_TRADE): real requests only, at most one every 30 frames (10 in an open trade).
    private void Automate(int frame, PlayerTradeView? active)
    {
        string? mode = _options.PlayerTradeAuto;
        if (mode is null || frame < 30 || frame < _nextAutoFrame || !_session.IsReady)
        {
            return;
        }

        _nextAutoFrame = frame + (active is { IsWindowOpen: true } ? 10 : 30);
        if (this.TryFindNearestPlayer(out ulong nearest) && !_hud.State.PlayerTargets.Contains(nearest))
        {
            _hud.State.FocusPlayerTarget(nearest);
        }

        if (active is { IsWindowOpen: true } open && mode is "request" or "accept")
        {
            if (open.SessionId != _autoOfferedSession)
            {
                _autoOfferedSession = open.SessionId;
                Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
                _session.CopyInventorySlots(bag);
                PlayerTradeLine[] lines = new PlayerTradeLine[3];
                int count = 0;
                for (int i = 0; i < PlayerInventoryLayout.BagLimit && count < lines.Length; i++)
                {
                    if (!bag[i].IsEmpty)
                    {
                        lines[count++] = new PlayerTradeLine((ushort)i, bag[i] with { Quantity = Math.Min(bag[i].Quantity, ushort.MaxValue) });
                    }
                }

                _ = _session.PlayerTrade.TrySetOffer(open, Math.Min(250L, _session.LocalPlayerGold), lines.AsSpan(0, count));
            }
            else if (!open.MyLocked && (open.MyLines.Count > 0 || open.MyGold > 0))
            {
                _ = _session.PlayerTrade.TrySend(open, PlayerTradeAction.Lock);
            }

            return;
        }

        if (mode == "accept" && FirstLive(_session.PlayerTrade.Invites, _clock.GetUtcNow()) is { } invite)
        {
            _ = _session.PlayerTrade.TryRespond(invite.RequesterNetworkId, accept: true);
        }
        else if (mode == "request" && active is null && nearest != 0UL && frame % 180 < 30)
        {
            _ = _session.PlayerTrade.TryRequest(nearest);
        }
    }

    private void AnswerCard(InvitationHit hit, in Invitation invitation)
    {
        IPlayerTradeSession trade = _session.PlayerTrade;
        if (hit == InvitationHit.Accept)
        {
            _ = trade.TryRespond(invitation.Key, accept: true);
        }
        else if (hit == InvitationHit.Dismiss)
        {
            _ = invitation.IsOwn && _ownRequest is { } asked
                ? trade.TrySend(asked, PlayerTradeAction.Cancel)
                : trade.TryRespond(invitation.Key, accept: false);
        }
    }

    // The server tells only the requester that the request waits, with no time: it is counted from the first sight of it.
    private Invitation? OwnRequest(PlayerTradeView? active, DateTimeOffset now)
    {
        if (active is not { Phase: PlayerTradePhase.Requested })
        {
            _requestSeen = 0U;
            _ownRequest = null;
            return null;
        }

        if (active.SessionId != _requestSeen)
        {
            _requestSeen = active.SessionId;
            _requestSince = now;
        }

        _ownRequest = active;
        return new Invitation(
            InvitationKind.Trade,
            active.PartnerNetworkId,
            active.PartnerName,
            IsOwn: true,
            _requestSince,
            _requestSince.AddSeconds(OfferLifetimes.TradeSeconds));
    }

    private bool TryFindNearestPlayer(out ulong networkId)
    {
        networkId = 0UL;
        float best = float.MaxValue;
        Vector2 me = _session.LocalPlayerInterpolatedPosition;
        IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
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
