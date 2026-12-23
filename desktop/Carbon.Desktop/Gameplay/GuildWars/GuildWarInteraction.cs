// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Configuration;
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
/// <param name="options">Desktop options (the screenshot tool's <c>CARBON_WAR</c>).</param>
internal sealed class GuildWarInteraction(IWorldSession session, HudOverlayRenderer hud, DesktopOptions options)
{
    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly DesktopOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private DateTimeOffset _lastNoticeSeen;
    private int _phaseFrame;
    private GuildWarPhase _phase;
    private int _nextAutoFrame;

    /// <summary>Mirrors the war into the HUD once a frame.</summary>
    /// <param name="frame">Frame counter (the screenshot automation).</param>
    public void Sync(int frame)
    {
        IGuildWarSession wars = _session.GuildWars;
        GuildWarView? current = wars.Current;
        _hud.State.GuildWar = current;
        GuildWarPhase phase = current?.Phase ?? GuildWarPhase.None;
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

                _hud.PushNotification(line, result == GuildWarResult.Victory ? NoticeTone.Success : NoticeTone.Warning);
            }
        }

        this.Automate(frame);
    }

    /// <summary>Handles a click on the war panel.</summary>
    /// <returns><see langword="true"/> when the click was used here.</returns>
    public bool HandleHudClick(in DesktopInputFrame input, int width, int height)
    {
        if (!input.LeftClickPressed || _hud.State.GuildWar is not { } war)
        {
            return false;
        }

        Carbon.Desktop.Ui.Skin.UiScaleState ui = _hud.UiScale;
        ui.Resize(width, height);
        Vector2 mouse = ui.ToCanvas(input.MouseScreenPosition);
        GuildWarAction action = GuildWarWidget.ButtonAction(war);
        if (action != GuildWarAction.None && GuildWarWidget.ButtonRect(ui.CanvasWidth, war).Contains(mouse))
        {
            _ = _session.GuildWars.TrySend(action, string.Empty);
            return true;
        }

        return GuildWarWidget.Rect(ui.CanvasWidth, war).Contains(mouse);
    }

    /// <summary>Challenges the guild with <paramref name="tag"/> (<c>/war TAG</c>).</summary>
    /// <param name="tag">Guild tag.</param>
    public void Challenge(string tag)
    {
        if (_session.GuildWars.TrySend(GuildWarAction.Challenge, tag))
        {
            _hud.PushNotification(GameText.Format("guild_war.challenge_sent", new TextArg("tag", tag)));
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
            _ = _session.GuildWars.TrySend(GuildWarAction.Challenge, mode["challenge:".Length..]);
        }
        else if (mode == "accept" && war is { Phase: GuildWarPhase.Challenged, Incoming: true })
        {
            _ = _session.GuildWars.TrySend(GuildWarAction.Accept, string.Empty);
        }

        if (war is { Phase: GuildWarPhase.SignUp, SignedUp: false })
        {
            _ = _session.GuildWars.TrySend(GuildWarAction.SignUp, string.Empty);
        }
    }
}
