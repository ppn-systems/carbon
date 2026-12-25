// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Duels;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Duels;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Duels;

/// <summary>
/// The scene's side of duels (ADR-084): mirrors the server's duel into the HUD, says how it ended, and turns clicks on the
/// notice and <c>/duel</c> into requests. The server decides every hit, result and clock.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD that draws the duel notice.</param>
/// <param name="options">Desktop options (the screenshot tool's <c>CARBON_DUEL</c>).</param>
internal sealed class DuelInteraction(IWorldSession session, HudOverlayRenderer hud, DesktopOptions options)
{
    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly DesktopOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private DateTimeOffset _lastEndSeen;
    private DuelView? _source;
    private DuelView? _named;
    private ulong _opponentId;
    private string _opponentName = string.Empty;
    private ulong _invitedBy;
    private string _invitedByName = string.Empty;
    private DuelPhase _phase;
    private int _fightFrame;
    private int _nextAutoFrame;

    /// <summary>Mirrors the duel into the HUD once a frame.</summary>
    /// <param name="frame">Frame counter (the screenshot automation).</param>
    public void Sync(int frame)
    {
        IDuelSession duels = _session.Duels;
        HudUiState state = _hud.State;
        DuelView? current = duels.Current;

        // An invitation that ran out may never be followed by a word (the line dropped).
        state.Duel = current is { Phase: DuelPhase.Invited } && current.EndsAt <= DateTimeOffset.UtcNow ? null : this.WithName(current);
        DuelPhase phase = state.Duel?.Phase ?? DuelPhase.None;

        // Answered, refused, run out or taken back: the invitation's chat line loses its buttons with it.
        ulong invitedBy = state.Duel is { Phase: DuelPhase.Invited, Incoming: true } invitation ? invitation.OpponentNetworkId : 0UL;
        if (invitedBy != _invitedBy)
        {
            if (_invitedBy != 0UL)
            {
                this.CloseInvitationLine(_invitedByName);
            }

            _invitedBy = invitedBy;
            _invitedByName = string.Empty;
        }

        // The inviter may come into view after the invitation did.
        if (_invitedByName.Length == 0 && invitedBy != 0UL)
        {
            _invitedByName = this.NameOf(invitedBy);
        }

        if (phase == DuelPhase.Fighting && _phase != DuelPhase.Fighting)
        {
            _fightFrame = frame;
            _hud.PushNotification(GameText.Get("duel.start"), NoticeTone.Warning);
        }

        _phase = phase;
        (DuelResult result, ulong opponentId, DateTimeOffset at) = duels.LastEnd;
        if (at != _lastEndSeen && at != default)
        {
            _lastEndSeen = at;
            if (result != DuelResult.None)
            {
                _hud.PushNotification(
                    GameText.Format(ResultKey(result), new TextArg("name", this.NameOf(opponentId))),
                    result == DuelResult.Victory ? NoticeTone.Success : NoticeTone.Warning);
            }
        }

        this.Automate(frame);
    }

    // The server names the opponent by id; the name comes from the player in view and is kept for after they leave.
    private DuelView? WithName(DuelView? current)
    {
        if (!ReferenceEquals(current, _source))
        {
            _source = current;
            _named = current is null ? null : current with { OpponentName = this.NameOf(current.OpponentNetworkId) };
        }

        return _named;
    }

    private string NameOf(ulong networkId)
    {
        IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].NetworkId == networkId && remotes[i].Kind == EntityKind.Player)
            {
                _opponentId = networkId;
                _opponentName = remotes[i].Name ?? string.Empty;
                return _opponentName;
            }
        }

        return networkId == _opponentId ? _opponentName : string.Empty;
    }

    /// <summary>Handles a click on the duel notice.</summary>
    /// <returns><see langword="true"/> when the click was used here.</returns>
    public bool HandleHudClick(in DesktopInputFrame input, int width, int height)
    {
        if (!input.LeftClickPressed || _hud.State.Duel is not { } duel)
        {
            return false;
        }

        Carbon.Desktop.Ui.Skin.UiScaleState ui = _hud.UiScale;
        ui.Resize(width, height);
        Vector2 mouse = ui.ToCanvas(input.MouseScreenPosition);
        float top = _hud.State.TradeInvite is not null ? PlayerTradeInviteWidget.ColumnInset : 0f;
        if (DuelWidget.CanAccept(duel) && DuelWidget.AcceptRect(ui.CanvasWidth, top).Contains(mouse))
        {
            this.Answer(DuelAction.Accept, duel);
            return true;
        }

        if (DuelWidget.CancelRect(ui.CanvasWidth, top).Contains(mouse))
        {
            // Forfeit also withdraws an invitation the local player sent.
            this.Answer(DuelWidget.CanAccept(duel) ? DuelAction.Decline : DuelAction.Forfeit, duel);
            return true;
        }

        return DuelWidget.Rect(ui.CanvasWidth, top).Contains(mouse);
    }

    // The card stays until the server says so; the chat line of an answered invitation goes at once.
    private void Answer(DuelAction action, DuelView duel)
    {
        if (_session.Duels.TrySend(action, duel.OpponentNetworkId) && action is DuelAction.Accept or DuelAction.Decline)
        {
            this.CloseInvitationLine(duel.OpponentName);
        }
    }

    // Only that sender's line. A sender never seen has no name to go by: then every duel line, as one waits at a time.
    private void CloseInvitationLine(string sender) =>
        _hud.State.Chat.Offers.CloseAll(SystemNoticeKind.DuelInvite, sender.Length > 0 ? sender : null);

    /// <summary>Challenges the player in view named <paramref name="name"/> (<c>/duel name</c>).</summary>
    /// <param name="name">Character name, any case.</param>
    public void InviteByName(string name)
    {
        IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].Kind == EntityKind.Player && string.Equals(remotes[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                if (_session.Duels.TrySend(DuelAction.Invite, remotes[i].NetworkId))
                {
                    _hud.PushNotification(GameText.Get("duel.invite_sent"));
                }

                return;
            }
        }

        _hud.PushNotification(GameText.Format("duel.no_player", new TextArg("name", name)), NoticeTone.Warning);
    }

    /// <summary>Gets whether a screenshot should wait for the duel the <c>CARBON_DUEL</c> mode drives.</summary>
    /// <param name="frame">Frame counter.</param>
    /// <returns><see langword="true"/> while the capture should wait (up to frame 1800).</returns>
    public bool IsCaptureWaiting(int frame) => frame < 1800 && _options.DuelAuto switch
    {
        "invited" => _hud.State.Duel is not { Phase: DuelPhase.Invited },
        "accept" => _hud.State.Duel is not { Phase: DuelPhase.Fighting } || frame < _fightFrame + 45,
        "forfeit" => _lastEndSeen == default,
        _ => false,
    };

    /// <summary>Gets the localization key of a duel's end or refusal.</summary>
    internal static string ResultKey(DuelResult result) => result switch
    {
        DuelResult.Victory => "duel.result.victory",
        DuelResult.Defeat => "duel.result.defeat",
        DuelResult.Draw => "duel.result.draw",
        DuelResult.Cancelled => "duel.result.cancelled",
        DuelResult.Declined => "duel.result.declined",
        DuelResult.Expired => "duel.result.expired",
        DuelResult.TooFar => "duel.result.too_far",
        DuelResult.Busy => "duel.result.busy",
        DuelResult.InCombat => "duel.result.in_combat",
        DuelResult.Dead => "duel.result.dead",
        DuelResult.NotHere => "duel.result.not_here",
        DuelResult.Blocked => "duel.result.blocked",
        DuelResult.RateLimited => "duel.result.rate_limited",
        DuelResult.None or DuelResult.NotFound or _ => "duel.result.not_found",
    };

    // Screenshot automation (CARBON_DUEL): real requests only, at most one every 30 frames.
    private void Automate(int frame)
    {
        string? mode = _options.DuelAuto;
        if (mode is null || frame < 30 || frame < _nextAutoFrame || !_session.IsReady)
        {
            return;
        }

        _nextAutoFrame = frame + 30;
        DuelView? duel = _hud.State.Duel;
        if (mode == "invite" && duel is null)
        {
            IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
            for (int i = 0; i < remotes.Count; i++)
            {
                if (remotes[i].Kind == EntityKind.Player)
                {
                    _ = _session.Duels.TrySend(DuelAction.Invite, remotes[i].NetworkId);
                    _nextAutoFrame = frame + 450; // three a minute is the server's limit
                    return;
                }
            }
        }
        else if (mode is "accept" or "forfeit" && duel is { Phase: DuelPhase.Invited, Incoming: true })
        {
            _ = _session.Duels.TrySend(DuelAction.Accept, duel.OpponentNetworkId);
        }
        else if (mode == "forfeit" && duel is { Phase: DuelPhase.Fighting } && frame > _fightFrame + 45)
        {
            _ = _session.Duels.TrySend(DuelAction.Forfeit, 0UL);
        }
    }
}
