// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.War;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Numerics;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.GuildWars;
using Carbon.Desktop.Input;

namespace Carbon.Desktop.Gameplay.GuildWars;

/// <summary>
/// The scene's side of guild wars (ADR-097): mirrors the server's war into the HUD, says how it ended or why a request was
/// refused, and turns the panel's button and <c>/war</c> into requests. The accept and sign-up lines of the chat are the
/// generic offers. The server decides everything else.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD that draws the war panel.</param>
/// <param name="options">What the client does by itself (the screenshot tool's <c>CARBON_WAR</c>).</param>
internal sealed class GuildWarInteraction(IWorldSession session, HudOverlayRenderer hud, AutomationOptions options)
{
    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly AutomationOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private DateTimeOffset _lastNoticeSeen;
    private int _phaseFrame;
    private GuildWarPhase _phase;
    private bool _signedUp;
    private int _nextAutoFrame;

    /// <summary>Mirrors the war into the HUD once a frame.</summary>
    /// <param name="frame">Frame counter (the screenshot automation).</param>
    public void Sync(int frame)
    {
        IGuildWarSession wars = _session.GuildWars;
        GuildWarView? current = wars.Current;
        _hud.State.GuildWar = current;
        GuildWarPhase phase = current?.Phase ?? GuildWarPhase.None;
        bool signedUp = current?.SignedUp ?? false;
        this.CloseSettledOffers(phase, signedUp);
        _signedUp = signedUp;
        if (phase != _phase)
        {
            _phase = phase;
            _phaseFrame = frame;
        }

        (GuildWarResult result, string opponent, int renown, DateTimeOffset at) = wars.LastNotice;
        if (at != _lastNoticeSeen && at != default)
        {
            _lastNoticeSeen = at;
            if (result != GuildWarResult.None)
            {
                string line = GameText.Get(GuildWarWidget.ResultKey(result));
                if (opponent.Length > 0)
                {
                    line = renown > 0
                        ? GameText.Format("guild_war.ended_renown", new TextArg("result", line), new TextArg("name", opponent), new TextArg("renown", renown))
                        : GameText.Format("guild_war.ended", new TextArg("result", line), new TextArg("name", opponent));
                }

                _hud.Toasts.Push(line, result == GuildWarResult.Victory ? NoticeTone.Success : NoticeTone.Warning);
            }
        }

        this.Automate(frame);
    }

    /// <summary>Handles a click on the war panel.</summary>
    /// <returns><see langword="true"/> when the click was used here.</returns>
    public bool HandleHudClick(in DesktopInputFrame input, int width, int height)
    {
        if (!input.LeftClickPressed)
        {
            return false;
        }

        Carbon.Desktop.Ui.Skin.UiScaleState ui = _hud.UiScale;
        ui.Resize(width, height);
        Vector2 mouse = ui.ToCanvas(input.MouseScreenPosition);
        GuildWarView? war = _hud.State.GuildWar;
        if (!GuildWarWidget.Covers(war, ui.CanvasWidth, mouse))
        {
            return false;
        }

        GuildWarAction action = GuildWarWidget.ButtonAction(war);
        if (action != GuildWarAction.None && GuildWarWidget.ButtonRect(ui.CanvasWidth, war).Contains(mouse))
        {
            this.Press(action);
            return true;
        }

        GuildWarAction second = GuildWarWidget.SecondButtonAction(war);
        if (second != GuildWarAction.None && GuildWarWidget.SecondButtonRect(ui.CanvasWidth, war).Contains(mouse))
        {
            this.Press(second);
            return true;
        }

        return true;
    }

    // The server refuses a member's answer too; saying so here spares the trip.
    private void Press(GuildWarAction action)
    {
        if (action is GuildWarAction.Accept or GuildWarAction.Decline && !_hud.State.CanAnswerGuildWar)
        {
            _hud.Toasts.Push(GameText.Get(GuildWarWidget.ResultKey(GuildWarResult.NotOfficer)), NoticeTone.Warning);
            return;
        }

        _ = action switch
        {
            GuildWarAction.Accept => _session.GuildWars.TryAccept(),
            GuildWarAction.Decline => _session.GuildWars.TryDecline(),
            GuildWarAction.SignUp => _session.GuildWars.TrySignUp(),
            GuildWarAction.Leave => _session.GuildWars.TryLeave(),
            GuildWarAction.Challenge or GuildWarAction.None or _ => false,
        };
    }

    // An answered or lapsed challenge and a joined or closed sign-up take the chat's buttons with them, whoever acted.
    private void CloseSettledOffers(GuildWarPhase phase, bool signedUp)
    {
        if (_phase == GuildWarPhase.Challenged && phase != GuildWarPhase.Challenged)
        {
            _hud.State.Chat.Offers.CloseAll(SystemNoticeKind.GuildWarChallenge);
        }

        if (_phase == GuildWarPhase.SignUp && (phase != GuildWarPhase.SignUp || (signedUp && !_signedUp)))
        {
            _hud.State.Chat.Offers.CloseAll(SystemNoticeKind.GuildWarSignUp);
        }
    }

    /// <summary>Challenges the guild with <paramref name="tag"/> (<c>/war TAG</c>).</summary>
    /// <param name="tag">Guild tag.</param>
    public void Challenge(string tag)
    {
        if (_session.GuildWars.TryChallenge(tag))
        {
            _hud.Toasts.Push(GameText.Format("guild_war.challenge_sent", new TextArg("tag", tag)));
        }
    }

    /// <summary>Gets whether a screenshot should wait for the war the <c>CARBON_WAR</c> mode drives.</summary>
    /// <param name="frame">Frame counter.</param>
    /// <returns><see langword="true"/> while the capture should wait.</returns>
    public bool IsCaptureWaiting(int frame)
    {
        GuildWarPhase? wanted = _options.GuildWarCapture switch
        {
            "challenge" => GuildWarPhase.Challenged,
            "fight" => GuildWarPhase.Fighting,
            "result" => GuildWarPhase.Ended,
            _ => null,
        };

        return wanted is { } phase && frame < 200_000 && (_phase != phase || frame < _phaseFrame + 60);
    }

    // Screenshot automation (CARBON_WAR=accept|challenge:TAG): real requests only, at most one every 120 frames.
    private void Automate(int frame)
    {
        string? mode = _options.GuildWarAuto;
        if (mode is null || frame < 120 || frame < _nextAutoFrame || !_session.IsReady)
        {
            return;
        }

        _nextAutoFrame = frame + 120;
        GuildWarView? war = _hud.State.GuildWar;
        if (war is null && mode.StartsWith("challenge:", StringComparison.Ordinal) && _phaseFrame == 0)
        {
            _ = _session.GuildWars.TryChallenge(mode["challenge:".Length..]);
        }
        else if (mode == "accept" && war is { Phase: GuildWarPhase.Challenged, Incoming: true })
        {
            _ = _session.GuildWars.TryAccept();
        }

        if (war is { Phase: GuildWarPhase.SignUp, SignedUp: false })
        {
            _ = _session.GuildWars.TrySignUp();
        }
    }
}
