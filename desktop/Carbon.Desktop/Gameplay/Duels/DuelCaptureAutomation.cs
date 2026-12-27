// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Duels;

namespace Carbon.Desktop.Gameplay.Duels;

/// <summary>
/// The screenshot tool's duelist (<c>CARBON_DUEL</c>): <c>invite</c> challenges the nearest player, <c>accept</c> and
/// <c>counting</c> accept, <c>forfeit</c> accepts and then gives up, <c>yield</c> challenges and then gives up; <c>won</c>
/// accepts and waits for the other to give up.
/// Real requests only, at most one every 30 frames.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="mode">The mode, or <see langword="null"/> when no capture drives the duel.</param>
internal sealed class DuelCaptureAutomation(IWorldSession session, string? mode)
{
    private const int FrameLimit = 1800;
    private const int SettleFrames = 45;
    private const int EndingFrames = 8;

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private DuelPhase _phase;
    private DateTimeOffset _endSeen;
    private int _nextFrame;
    private int _countdownFrame;
    private int _fightFrame;
    private int _endFrame;

    /// <summary>Gets whether a screenshot should wait for the duel the mode drives (up to frame 1800).</summary>
    public bool IsCaptureWaiting(int frame, DuelView? duel) => frame < FrameLimit && mode switch
    {
        "invited" => duel is not { Phase: DuelPhase.Invited },
        "counting" => duel is not { Phase: DuelPhase.Countdown } || frame < _countdownFrame + (SettleFrames / 2),
        "accept" => duel is not { Phase: DuelPhase.Fighting } || frame < _fightFrame + SettleFrames,
        "forfeit" or "won" => _endFrame == 0 || frame < _endFrame + EndingFrames,
        _ => false,
    };

    /// <summary>Follows the duel and sends what the mode asks for.</summary>
    public void Step(int frame, DuelView? duel)
    {
        if (mode is null)
        {
            return;
        }

        DuelPhase phase = duel?.Phase ?? DuelPhase.None;
        if (phase != _phase)
        {
            _phase = phase;
            _countdownFrame = phase == DuelPhase.Countdown ? frame : _countdownFrame;
            _fightFrame = phase == DuelPhase.Fighting ? frame : _fightFrame;
        }

        DateTimeOffset ended = _session.Duels.LastEnd.At;
        if (ended != _endSeen && ended != default)
        {
            _endSeen = ended;
            _endFrame = frame;
        }

        if (frame >= 30 && frame >= _nextFrame && _session.IsReady)
        {
            _nextFrame = frame + 30;
            this.Act(frame, duel);
        }
    }

    private void Act(int frame, DuelView? duel)
    {
        if (mode is "invite" or "yield" && duel is null)
        {
            IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
            for (int i = 0; i < remotes.Count; i++)
            {
                if (remotes[i].Kind == EntityKind.Player)
                {
                    _ = _session.Duels.TrySend(DuelAction.Invite, remotes[i].NetworkId);
                    _nextFrame = frame + 450; // three a minute is the server's limit
                    return;
                }
            }
        }
        else if (mode is "accept" or "counting" or "forfeit" or "won" && duel is { Phase: DuelPhase.Invited, Incoming: true })
        {
            _ = _session.Duels.TrySend(DuelAction.Accept, duel.OpponentNetworkId);
        }
        else if (mode is "forfeit" or "yield" && duel is { Phase: DuelPhase.Fighting } && frame > _fightFrame + SettleFrames)
        {
            _ = _session.Duels.TrySend(DuelAction.Forfeit, 0UL);
        }
    }
}
