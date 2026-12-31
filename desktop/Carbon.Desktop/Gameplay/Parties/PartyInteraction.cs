// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Social.Invitations;
using Carbon.Desktop.Hud.Social.Party;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Parties;

/// <summary>
/// The scene's side of parties (ADR-101): mirrors the roster into the HUD and turns the frame's buttons, the social
/// window's invite and the chat commands into requests. The invite itself is a generic chat offer.
/// </summary>
/// <param name="terrain">Whether the hero is in the world.</param>
/// <param name="parties">The party.</param>
/// <param name="chat">What answers an offer in the chat.</param>
/// <param name="hud">HUD that draws the party frame.</param>
/// <param name="options">What the client does by itself (the screenshot tool's <c>CARBON_PARTY</c>).</param>
/// <param name="time">The clock a second click is waited for by.</param>
internal sealed class PartyInteraction(IWorldTerrainView terrain, IPartySession parties, IChatSession chat, HudOverlayRenderer hud, AutomationOptions options, TimeProvider? time = null)
{
    /// <summary>How long a frame button waits for its second click.</summary>
    public static readonly TimeSpan ConfirmWindow = TimeSpan.FromSeconds(3);

    private const string AutoInvite = "invite:";

    private readonly IWorldTerrainView _terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
    private readonly IPartySession _parties = parties ?? throw new ArgumentNullException(nameof(parties));
    private readonly IChatSession _chat = chat ?? throw new ArgumentNullException(nameof(chat));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly AutomationOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly AskFirst<(PartyButton Button, string Name)> _ask = new(ConfirmWindow.TotalSeconds);
    private int _nextAutoFrame;
    private int _joinedFrame;

    /// <summary>Mirrors the party into the HUD once a frame and sends a pending invite of the social window.</summary>
    /// <param name="frame">Frame counter (the screenshot automation).</param>
    public void Sync(int frame)
    {
        PartyView? party = _parties.Current;
        if (party is not null && _hud.State.Party is null)
        {
            // In a party now, so no other invitation to one can be taken.
            _hud.State.Chat.Offers.CloseAll(SystemNoticeKind.PartyInvite);
        }

        _hud.State.Party = party;
        _hud.State.Pings = _parties.Pings;
        _joinedFrame = party is null ? 0 : _joinedFrame == 0 ? frame : _joinedFrame;
        string pending = _hud.SocialWindow.State.PendingPartyInvite;
        if (pending.Length > 0)
        {
            _hud.SocialWindow.State.PendingPartyInvite = string.Empty;
            this.Invite(pending);
        }

        this.Automate(frame);
    }

    /// <summary>Invites a player by name.</summary>
    public void Invite(string name) => _ = _parties.TryInvite(name);

    /// <summary>Removes a member.</summary>
    public void Kick(string name) => _ = _parties.TryKick(name);

    /// <summary>Hands the lead to a member.</summary>
    public void Promote(string name) => _ = _parties.TryPromote(name);

    /// <summary>Leaves the party.</summary>
    public void Leave() => _ = _parties.TryLeave();

    /// <summary>Ends the party.</summary>
    public void Disband() => _ = _parties.TryDisband();

    /// <summary>Handles a click on the party frame.</summary>
    /// <returns><see langword="true"/> when the click was used here.</returns>
    public bool HandleHudClick(in DesktopInputFrame input, int width, int height)
    {
        if (!input.LeftClickPressed)
        {
            return false;
        }

        if (this.HandleInvitationCard(in input, width, height))
        {
            return true;
        }

        Carbon.Desktop.Ui.Fonts.UiScaleState ui = _hud.UiScale;
        ui.Resize(width, height);
        Vector2 mouse = ui.ToCanvas(input.MouseScreenPosition);
        if (!PartyFrameWidget.Covers(_hud.State.Party, _hud.Surface.LeftColumn.Party, mouse))
        {
            return false;
        }

        PartyView party = _hud.State.Party;
        if (PartyFrameWidget.LeaveRect(_hud.Surface.LeftColumn.Party).Contains(mouse))
        {
            this.AskOnce(PartyButton.Leave, string.Empty);
            return true;
        }

        for (int i = 0; party.IsLeader && i < party.Members.Count; i++)
        {
            if (i != party.SelfIndex && PartyFrameWidget.PromoteRect(i, _hud.Surface.LeftColumn.Party).Contains(mouse))
            {
                this.AskOnce(PartyButton.Promote, party.Members[i].Name);
                return true;
            }

            if (i != party.SelfIndex && PartyFrameWidget.KickRect(i, _hud.Surface.LeftColumn.Party).Contains(mouse))
            {
                this.AskOnce(PartyButton.Kick, party.Members[i].Name);
                return true;
            }
        }

        return true;
    }

    // The party invitation's card sends what its chat line's buttons send.
    private bool HandleInvitationCard(in DesktopInputFrame input, int width, int height)
    {
        (Vector2 mouse, int canvasWidth, _) = CanvasPointer.Of(_hud, input.MouseScreenPosition, width, height);
        InvitationHit hit = _hud.State.Invitations.HitTest(mouse, canvasWidth, out Invitation invitation);
        if (hit == InvitationHit.None || invitation.Kind != InvitationKind.Party)
        {
            return false;
        }

        if (hit != InvitationHit.Card && invitation.Line is { } line && _chat.TryAnswer(line.NoticeId, hit == InvitationHit.Accept))
        {
            _hud.State.Chat.Offers.Close(line);
        }

        return true;
    }

    // A frame button asks first; only the same click again, soon, sends the request. Typed commands are already deliberate.
    private void AskOnce(PartyButton button, string name)
    {
        double now = _time.GetUtcNow().ToUnixTimeMilliseconds() / 1000.0;
        if (_ask.IsDoubleClick(now) && _ask.WasAskedAbout((button, name)))
        {
            // Asked a moment ago: the same notice again would only read as two of them.
            return;
        }

        if (_ask.Press((button, name), now))
        {
            this.Press(button, name);
            return;
        }

        string key = button == PartyButton.Leave ? "party.confirm_leave" : button == PartyButton.Kick ? "party.confirm_kick" : "party.confirm_promote";
        _hud.Toasts.Push(GameText.Format(key, new TextArg("name", name)), NoticeTone.Warning);
    }

    private void Press(PartyButton button, string name)
    {
        switch (button)
        {
            case PartyButton.Leave:
                this.Leave();
                break;
            case PartyButton.Kick:
                this.Kick(name);
                break;
            case PartyButton.Promote:
                this.Promote(name);
                break;
            default:
                break;
        }
    }

    /// <summary>A button of the party frame that asks before it sends.</summary>
    private enum PartyButton
    {
        Leave,
        Kick,
        Promote,
    }

    /// <summary>Gets whether a screenshot should wait for the party the <c>CARBON_PARTY</c> mode forms.</summary>
    public bool IsCaptureWaiting(int frame)
    {
        if (_options.PartyCapture is null || frame >= 200_000)
        {
            return false;
        }

        if (string.Equals(_options.PartyCapture, "invite", StringComparison.Ordinal))
        {
            return !_hud.Elements.Chat.HasOpenOffer;
        }

        // Two seconds or so after joining, so the other members' vitals are in.
        return _joinedFrame == 0 || frame < _joinedFrame + 120;
    }

    // Screenshot automation (CARBON_PARTY=invite:Name|accept): real requests only, at most one every 240 frames.
    private void Automate(int frame)
    {
        string? mode = _options.PartyAuto;
        if (mode is null || frame < 120 || frame < _nextAutoFrame || !_terrain.IsReady)
        {
            return;
        }

        _nextAutoFrame = frame + 240;
        if (_hud.State.Party is null && mode.StartsWith(AutoInvite, StringComparison.OrdinalIgnoreCase))
        {
            this.Invite(mode[AutoInvite.Length..]);
        }
        else if (_hud.State.Party is null && string.Equals(mode, "accept", StringComparison.OrdinalIgnoreCase))
        {
            _ = _hud.Elements.Chat.AcceptOpenOffer(_chat);
        }
    }
}
