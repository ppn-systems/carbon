// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.Parties;

/// <summary>
/// The scene's side of parties (ADR-101): mirrors the roster into the HUD and turns the frame's buttons, the social
/// window's invite and the chat commands into requests. The invite itself is a generic chat offer.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD that draws the party frame.</param>
/// <param name="options">Desktop options (the screenshot tool's <c>CARBON_PARTY</c>).</param>
internal sealed class PartyInteraction(IWorldSession session, HudOverlayRenderer hud, DesktopOptions options)
{
    private const string AutoInvite = "invite:";

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly DesktopOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private int _nextAutoFrame;
    private int _joinedFrame;

    /// <summary>Mirrors the party into the HUD once a frame and sends a pending invite of the social window.</summary>
    /// <param name="frame">Frame counter (the screenshot automation).</param>
    public void Sync(int frame)
    {
        PartyView? party = _session.Parties.Current;
        if (party is not null && _hud.State.Party is null)
        {
            // In a party now, so no other invitation to one can be taken.
            _hud.State.Chat.CloseOffers(SystemNoticeKind.PartyInvite);
        }

        _hud.State.Party = party;
        _joinedFrame = party is null ? 0 : _joinedFrame == 0 ? frame : _joinedFrame;
        string pending = _hud.State.Social.PendingPartyInvite;
        if (pending.Length > 0)
        {
            _hud.State.Social.PendingPartyInvite = string.Empty;
            this.Send(PartyAction.Invite, pending);
        }

        this.Automate(frame);
    }

    /// <summary>Sends one request.</summary>
    public void Send(PartyAction action, string name) => _ = _session.Parties.TrySend(action, name);

    /// <summary>Handles a click on the party frame.</summary>
    /// <returns><see langword="true"/> when the click was used here.</returns>
    public bool HandleHudClick(in DesktopInputFrame input, int width, int height)
    {
        if (!input.LeftClickPressed || _hud.State.Party is not { } party)
        {
            return false;
        }

        Carbon.Desktop.Ui.Skin.UiScaleState ui = _hud.UiScale;
        ui.Resize(width, height);
        Vector2 mouse = ui.ToCanvas(input.MouseScreenPosition);
        if (PartyFrameWidget.LeaveRect().Contains(mouse))
        {
            this.Send(PartyAction.Leave, string.Empty);
            return true;
        }

        for (int i = 0; party.IsLeader && i < party.Members.Count; i++)
        {
            if (i != party.SelfIndex && PartyFrameWidget.PromoteRect(i).Contains(mouse))
            {
                this.Send(PartyAction.Promote, party.Members[i].Name);
                return true;
            }

            if (i != party.SelfIndex && PartyFrameWidget.KickRect(i).Contains(mouse))
            {
                this.Send(PartyAction.Kick, party.Members[i].Name);
                return true;
            }
        }

        return PartyFrameWidget.Rect(party).Contains(mouse);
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
            return !_hud.HasOpenChatOffer;
        }

        // Two seconds or so after joining, so the other members' vitals are in.
        return _joinedFrame == 0 || frame < _joinedFrame + 120;
    }

    // Screenshot automation (CARBON_PARTY=invite:Name|accept): real requests only, at most one every 240 frames.
    private void Automate(int frame)
    {
        string? mode = _options.PartyAuto;
        if (mode is null || frame < 120 || frame < _nextAutoFrame || !_session.IsReady)
        {
            return;
        }

        _nextAutoFrame = frame + 240;
        if (_hud.State.Party is null && mode.StartsWith(AutoInvite, StringComparison.OrdinalIgnoreCase))
        {
            this.Send(PartyAction.Invite, mode[AutoInvite.Length..]);
        }
        else if (_hud.State.Party is null && string.Equals(mode, "accept", StringComparison.OrdinalIgnoreCase))
        {
            _ = _hud.AcceptOpenChatOffer(_session.Chat);
        }
    }
}
