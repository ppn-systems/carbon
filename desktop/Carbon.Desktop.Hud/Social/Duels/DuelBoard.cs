// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Duels;
using Carbon.Desktop.Abstractions.World.Social;

namespace Carbon.Desktop.Hud.Social.Duels;

/// <summary>
/// What a duel that runs or has just ended looks like on screen (ADR-084): both bars, the clock, the countdown's number,
/// the word for the start, the way back and the ending. It follows the server's state and counts only to show it.
/// </summary>
internal sealed class DuelBoard
{
    public const float EnterSeconds = 0.19f;
    public const float LeaveSeconds = 0.13f;
    public const float StrikeSeconds = 0.12f;
    public const float FightWordSeconds = 0.6f;
    public const float EndingSeconds = 1.6f;

    private DuelSide _own;
    private DuelSide _theirs;
    private DateTimeOffset _endingSeen;
    private ulong _opponent;
    private bool _running;
    private bool _fought;
    private float _leaving;

    /// <summary>Gets whether the banner is on screen, also while it shows the ending or leaves.</summary>
    public bool IsShown { get; private set; }

    /// <summary>Gets whether a countdown or a fight runs, so the duel can be given up.</summary>
    public bool CanGiveUp => this.IsShown && _running;

    public DuelPhase Phase { get; private set; }

    public string OwnName { get; private set; } = string.Empty;

    public string OpponentName { get; private set; } = string.Empty;

    public DuelSide Own => _own;

    public DuelSide Theirs => _theirs;

    /// <summary>Gets the time left of the fight.</summary>
    public TimeSpan Clock { get; private set; }

    /// <summary>Gets the countdown's number (3, 2, 1), or 0 when no countdown runs.</summary>
    public int Number { get; private set; }

    /// <summary>Gets the seconds since <see cref="Number"/> changed.</summary>
    public float NumberAge { get; private set; }

    /// <summary>Gets the seconds since the fight began, or a time past the word when none began here.</summary>
    public float FightAge { get; private set; } = float.MaxValue;

    public bool ShowsFightWord => _running && this.FightAge < FightWordSeconds;

    /// <summary>Gets the seconds left to come back to the ring, or 0 while inside.</summary>
    public int ReturnSeconds { get; private set; }

    /// <summary>Gets how the duel ended, or <see cref="DuelResult.None"/> while it runs.</summary>
    public DuelResult Ending { get; private set; }

    public float EndingAge { get; private set; }

    /// <summary>Gets the seconds the banner has shown.</summary>
    public float Age { get; private set; }

    /// <summary>Gets how much of the banner shows, 0 to 1.</summary>
    public float Opacity => _leaving > 0f
        ? MathF.Max(0f, 1f - (_leaving / LeaveSeconds))
        : Math.Clamp(this.Age / EnterSeconds, 0f, 1f);

    /// <summary>Gets how far the banner has left, 0 to 1.</summary>
    public float Leaving => Math.Clamp(_leaving / LeaveSeconds, 0f, 1f);

    /// <summary>Follows the server's duel by one frame.</summary>
    /// <param name="duel">The duel as last pushed; an invitation is none of the banner's business.</param>
    /// <param name="ending">The latest ending.</param>
    /// <param name="ownName">The local character's name.</param>
    /// <param name="ownShare">The local player's health share.</param>
    /// <param name="opponentShare">The opponent's health share, or <see langword="null"/> while out of view.</param>
    /// <param name="dt">Frame seconds.</param>
    /// <param name="now">The frame's time.</param>
    public void Step(
        DuelView? duel, DuelEnding? ending, string ownName, float ownShare, float? opponentShare, float dt, DateTimeOffset now)
    {
        dt = MathF.Max(0f, dt);
        if (duel is { Phase: DuelPhase.Countdown or DuelPhase.Fighting })
        {
            this.Follow(duel, ending, ownName, ownShare, opponentShare, dt, now);
        }
        else if (this.IsShown)
        {
            this.Finish(ending, dt);
        }
    }

    /// <summary>Takes the banner off the screen at once.</summary>
    public void Clear()
    {
        this.IsShown = false;
        _running = false;
        _opponent = 0UL;
        this.Number = 0;
        this.ReturnSeconds = 0;
        this.Ending = DuelResult.None;
        this.FightAge = float.MaxValue;
        _leaving = 0f;
    }

    private void Follow(DuelView duel, DuelEnding? ending, string ownName, float ownShare, float? opponentShare, float dt, DateTimeOffset now)
    {
        if (!_running || duel.OpponentNetworkId != _opponent)
        {
            this.Clear();
            this.IsShown = true;
            _running = true;
            _opponent = duel.OpponentNetworkId;
            _fought = false;

            // What was said before this duel is not about it. One said while it still shows as running is, and waits.
            _endingSeen = ending?.At ?? default;
            this.Age = 0f;
            _own.Reset(ownShare);
            _theirs.Reset(opponentShare ?? 1f);
        }

        this.Age += dt;
        this.NumberAge += dt;
        this.FightAge = this.FightAge == float.MaxValue ? float.MaxValue : this.FightAge + dt;
        this.Phase = duel.Phase;
        this.OwnName = ownName;
        this.OpponentName = duel.OpponentName;
        _own.Step(ownShare, dt);
        _theirs.Step(opponentShare, dt);
        this.ReturnSeconds = duel.ReturnBy is { } returnBy ? Math.Max(1, (int)Math.Ceiling((returnBy - now).TotalSeconds)) : 0;

        TimeSpan left = duel.EndsAt - now;
        if (duel.Phase == DuelPhase.Countdown)
        {
            // A late state of the fight holds the last number; the word comes with the server, never before it.
            int number = Math.Clamp((int)Math.Ceiling(left.TotalSeconds), 1, DuelTimings.CountdownSeconds);
            if (number != this.Number)
            {
                this.Number = number;
                this.NumberAge = 0f;
            }

            return;
        }

        this.Number = 0;
        this.Clock = left;
        if (!_fought)
        {
            _fought = true;
            this.FightAge = 0f;
        }
    }

    // The duel is gone from the server's state: a fought one says how it went, then the banner leaves.
    private void Finish(DuelEnding? ending, float dt)
    {
        if (_running)
        {
            _running = false;
            this.Number = 0;
            this.ReturnSeconds = 0;
            if (ending is { IsFought: true } said && said.At != _endingSeen)
            {
                this.Ending = said.Result;
                this.EndingAge = 0f;
            }
        }

        if (this.Ending != DuelResult.None && this.EndingAge < EndingSeconds)
        {
            this.EndingAge += dt;
            this.Age += dt;
            _own.Step(_own.Share, dt);
            _theirs.Step(_theirs.IsStale ? null : _theirs.Share, dt);
            return;
        }

        _leaving += MathF.Max(dt, 0.0001f);
        if (_leaving >= LeaveSeconds)
        {
            this.Clear();
        }
    }
}
