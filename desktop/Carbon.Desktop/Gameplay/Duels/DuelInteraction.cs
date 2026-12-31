// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Social.Duels;
using Carbon.Desktop.Hud.Social.Invitations;
using Carbon.Desktop.Input;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Gameplay.Duels;

/// <summary>
/// The scene's side of duels (ADR-084): mirrors the server's duel into the HUD, says how it ended, and turns clicks on the
/// invitation card, the banner and <c>/duel</c> into requests. The server decides every hit, result and clock.
/// </summary>
/// <param name="terrain">Who stands near, and whether the hero is in the world.</param>
/// <param name="duels">The duels.</param>
/// <param name="hud">HUD that draws the duel.</param>
/// <param name="options">What the client does by itself (the screenshot tool's <c>CARBON_DUEL</c>).</param>
internal sealed class DuelInteraction(IWorldTerrainView terrain, IDuelSession duels, HudOverlayRenderer hud, AutomationOptions options)
{
    private readonly IWorldTerrainView _terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
    private readonly IDuelSession _duels = duels ?? throw new ArgumentNullException(nameof(duels));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly DuelCaptureAutomation _automation = new(terrain, duels, (options ?? throw new ArgumentNullException(nameof(options))).DuelAuto);
    private DateTimeOffset _lastEndSeen;
    private DuelView? _source;
    private DuelView? _named;
    private ulong _opponentId;
    private string _opponentName = string.Empty;
    private ulong _invitedBy;
    private string _invitedByName = string.Empty;
    private DuelPhase _phase;

    /// <summary>Raised the moment the fight begins, for the sound the scene gives it.</summary>
    public event Action? FightStarted;

    /// <summary>Mirrors the duel into the HUD once a frame.</summary>
    /// <param name="frame">Frame counter (the screenshot automation).</param>
    public void Sync(int frame)
    {
        IDuelSession duels = _duels;
        HudUiState state = _hud.State;
        DuelView? current = duels.Current;

        // An invitation that ran out may never be followed by a word (the line dropped).
        state.Duel = current is { Phase: DuelPhase.Invited } && current.EndsAt <= state.FrameTime ? null : this.WithName(current);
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
            this.FightStarted?.Invoke();
        }

        _phase = phase;
        (DuelResult result, ulong opponentId, DateTimeOffset at) = duels.LastEnd;
        if (at != _lastEndSeen && at != default)
        {
            _lastEndSeen = at;
            DuelEnding ending = new(result, at);
            state.DuelEnding = ending;

            // A fought duel says its end under the banner; only a refusal or a call-off is a notice.
            if (result != DuelResult.None && !ending.IsFought)
            {
                _hud.Toasts.Push(GameText.Format(ResultKey(result), new TextArg("name", this.NameOf(opponentId))), NoticeTone.Warning);
            }
        }

        _automation.Step(frame, state.Duel);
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
        IReadOnlyList<RemoteEntityView> remotes = _terrain.RemoteEntities;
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

    /// <summary>Handles a click on the duel's invitation card or banner.</summary>
    /// <returns><see langword="true"/> when the click was used here.</returns>
    public bool HandleHudClick(in DesktopInputFrame input, int width, int height)
    {
        HudUiState state = _hud.State;
        if (!input.LeftClickPressed || state.Duel is not { } duel)
        {
            return false;
        }

        (Vector2 mouse, int canvasWidth, _) = CanvasPointer.Of(_hud, input.MouseScreenPosition, width, height);
        InvitationHit hit = state.Invitations.HitTest(mouse, canvasWidth, out Invitation invitation);
        if (hit != InvitationHit.None && invitation.Kind == InvitationKind.Duel && duel.Phase == DuelPhase.Invited)
        {
            if (hit == InvitationHit.Accept)
            {
                this.Accept(duel);
            }
            else if (hit == InvitationHit.Dismiss)
            {
                // Forfeit also withdraws an invitation the local player sent.
                if (invitation.IsOwn)
                {
                    _ = _duels.TryForfeit();
                }
                else
                {
                    this.Decline(duel);
                }
            }

            return true;
        }

        if (!DuelBannerLayout.Covers(state.DuelBoard, canvasWidth, _hud.Surface.TopStack.Duel, mouse))
        {
            return false;
        }

        RectangleF banner = DuelBannerLayout.Banner(canvasWidth, _hud.Surface.TopStack.Duel);
        if (DuelBannerLayout.GiveUp(in banner).Contains(mouse))
        {
            _ = _duels.TryForfeit();
        }

        return true;
    }

    // The card stays until the server says so; the chat line of an answered invitation goes at once.
    private void Accept(DuelView duel)
    {
        if (_duels.TryAccept(duel.OpponentNetworkId))
        {
            this.CloseInvitationLine(duel.OpponentName);
        }
    }

    private void Decline(DuelView duel)
    {
        if (_duels.TryDecline(duel.OpponentNetworkId))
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
        IReadOnlyList<RemoteEntityView> remotes = _terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            if (remotes[i].Kind == EntityKind.Player && string.Equals(remotes[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                if (_duels.TryInvite(remotes[i].NetworkId))
                {
                    _hud.Toasts.Push(GameText.Get("duel.invite_sent"));
                }

                return;
            }
        }

        _hud.Toasts.Push(GameText.Format("duel.no_player", new TextArg("name", name)), NoticeTone.Warning);
    }

    /// <summary>Gets whether a screenshot should wait for the duel the <c>CARBON_DUEL</c> mode drives.</summary>
    /// <param name="frame">Frame counter.</param>
    /// <returns><see langword="true"/> while the capture should wait.</returns>
    public bool IsCaptureWaiting(int frame) => _automation.IsCaptureWaiting(frame, _hud.State.Duel);

    /// <summary>Gets the localization key of a duel's end or refusal.</summary>
    internal static string ResultKey(DuelResult result) => result switch
    {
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
        DuelResult.None or DuelResult.NotFound
            // A fought end is said under the banner (DuelEnding.IsFought), never by a notice.
            or DuelResult.Victory or DuelResult.Defeat or DuelResult.Draw or _ => "duel.result.not_found",
    };
}
