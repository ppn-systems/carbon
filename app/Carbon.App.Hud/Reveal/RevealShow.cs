// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.App.Hud.Reveal;

/// <summary>
/// The reveal that is on screen: its clock, what a press and the close key do to it, and what waits behind it. It only
/// pictures what has already happened, so closing it at any moment changes nothing.
/// </summary>
internal sealed class RevealShow
{
    /// <summary>How long it stays when left alone, after everything is shown.</summary>
    public const float HoldSeconds = 6f;

    /// <summary>How long it takes to go.</summary>
    public const float FadeSeconds = 0.12f;

    /// <summary>How far the hero walks before it closes, in world units.</summary>
    public const float WalkAway = 160f;

    /// <summary>How long a result is looked at before a waiting draw of the same source takes its place.</summary>
    public const float LookSeconds = 0.6f;

    private const int MostWaiting = 4;

    /// <summary>The most things that can be still to show: the shown reveal's and the waiting ones'.</summary>
    public const int MostHidden = RevealContent.MostPrizes * (MostWaiting + 1);

    private readonly RevealContent?[] _waiting = new RevealContent?[MostWaiting];
    private int _waitingCount;
    private Vector2? _openedAt;
    private float _done;
    private float _leaving = -1f;
    private float _stepped = -1f;
    private bool _jumped;
    private RevealCue _cues;

    /// <summary>Gets what is shown, or nothing when no reveal is up.</summary>
    public RevealContent? Content { get; private set; }

    /// <summary>Gets whether the shown one brought the window up, and did not take over a window already there.</summary>
    public bool Rose { get; private set; }

    /// <summary>Gets the times of what is shown.</summary>
    public RevealTimeline Timeline { get; private set; }

    /// <summary>Gets the seconds the shown reveal has run.</summary>
    public float Elapsed { get; private set; }

    /// <summary>Gets the seconds the clock ran to at the last step, before this one.</summary>
    public float Previous { get; private set; }

    /// <summary>Gets whether a press or a new draw jumped the clock to the end just before the last step.</summary>
    public bool Skipped { get; private set; }

    /// <summary>Gets how many reveals were shown, which varies the pictures that roll past.</summary>
    public uint Shown { get; private set; }

    /// <summary>Gets whether a reveal is on screen.</summary>
    public bool IsOpen => this.Content is not null;

    /// <summary>Gets whether it is going.</summary>
    public bool IsLeaving => _leaving >= 0f;

    /// <summary>Gets whether anything is still to be shown.</summary>
    public bool IsRolling => this.Content is not null && this.Elapsed < this.Timeline.RollingEnd;

    /// <summary>Gets how much of it is seen: it fades in as it comes and out as it goes.</summary>
    public float Opacity =>
        this.Content is null ? 0f
        : _leaving >= 0f ? 1f - Math.Clamp(_leaving / FadeSeconds, 0f, 1f)
        : Math.Clamp(this.Elapsed / RevealTimeline.AppearSeconds, 0f, 1f);

    /// <summary>
    /// Writes the things that have not landed in a cell yet, the waiting draws' too, and returns how many. A reveal that
    /// is going hides nothing of its own.
    /// </summary>
    public int CopyHidden(Span<RevealPrize> into)
    {
        int count = 0;
        if (this.Content is { } content && !this.IsLeaving)
        {
            for (int i = 0; i < content.Prizes.Length; i++)
            {
                if (this.Elapsed < this.Timeline.LandAt(i))
                {
                    into[count++] = content.Prizes[i];
                }
            }
        }

        for (int w = 0; w < _waitingCount; w++)
        {
            foreach (RevealPrize prize in _waiting[w]!.Prizes)
            {
                into[count++] = prize;
            }
        }

        return count;
    }

    /// <summary>
    /// Shows <paramref name="content"/>. With another on screen it waits for that one; from the same source it ends the
    /// other's rolling first and comes after a short look, or at once when all of it was already shown.
    /// </summary>
    public void Show(RevealContent content, bool reduceMotion)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (this.Content is null)
        {
            this.Begin(content, reduceMotion);
            return;
        }

        if (content.Source == this.Content.Source)
        {
            if (!this.IsRolling)
            {
                this.Begin(content, reduceMotion);
                return;
            }

            this.Finish();
            _done = HoldSeconds - LookSeconds;
        }

        if (_waitingCount == MostWaiting)
        {
            // The things are in the hero's keeping already; the oldest picture is the one given up.
            _ = this.TakeWaiting();
        }

        _waiting[_waitingCount++] = content;
    }

    /// <summary>
    /// A press on the screen: takes the thing on the stage to its stop, or goes on to the next, and closes when all have
    /// been seen. A press on the button for the next draw asks for it instead.
    /// </summary>
    /// <param name="onRepeat">Whether the pointer is on that button.</param>
    public void Press(bool onRepeat)
    {
        if (this.Content is null || this.IsLeaving)
        {
            return;
        }

        if (this.IsRolling)
        {
            this.JumpTo(this.Timeline.Skip(this.Elapsed));
        }
        else if (onRepeat && this.Content.Repeat is { CanRepeat: true } repeat)
        {
            _done = 0f;
            repeat.Repeat();
        }
        else
        {
            this.Leave();
        }
    }

    /// <summary>Shows all that is still to come at once.</summary>
    public void ShowAll()
    {
        if (this.Content is not null && !this.IsLeaving)
        {
            // All at once: every cell has its thing, the last too.
            this.JumpTo(this.Timeline.LandAt(this.Timeline.Count - 1));
        }
    }

    /// <summary>The usual close key: shows all, and closes when everything is shown.</summary>
    public void Escape()
    {
        if (this.IsRolling)
        {
            this.ShowAll();
        }
        else
        {
            this.Press(onRepeat: false);
        }
    }

    /// <summary>Takes everything down at once, the waiting draws too: death, a lost connection, a hidden screen.</summary>
    public void Clear()
    {
        this.Content = null;
        _cues = RevealCue.None;
        Array.Clear(_waiting);
        _waitingCount = 0;
        _leaving = -1f;
        _openedAt = null;
    }

    /// <summary>Runs the clock and watches how far the hero has walked.</summary>
    /// <param name="dt">Seconds since the last step.</param>
    /// <param name="hero">Where the hero stands.</param>
    public void Step(float dt, Vector2 hero)
    {
        if (this.Content is null)
        {
            return;
        }

        this.Previous = _stepped;
        this.Skipped = _jumped;
        _jumped = false;
        this.Elapsed += dt;
        _stepped = this.Elapsed;
        _cues |= RevealSounds.Of(this);
        _openedAt ??= hero;
        if (_leaving >= 0f)
        {
            _leaving += dt;
            if (_leaving >= FadeSeconds)
            {
                this.Next();
            }

            return;
        }

        if (Vector2.DistanceSquared(hero, _openedAt.Value) > WalkAway * WalkAway)
        {
            this.Leave();
        }
        else if (!this.IsRolling && this.Elapsed >= this.Timeline.Length)
        {
            _done += dt;
            if (_done >= HoldSeconds)
            {
                // A waiting draw of the same source takes the place without the screen going dark between.
                if (_waitingCount > 0 && _waiting[0]!.Source == this.Content.Source)
                {
                    this.Next();
                }
                else
                {
                    this.Leave();
                }
            }
        }
    }

    /// <summary>Takes the cues of the steps since the last call.</summary>
    public RevealCue TakeCues()
    {
        RevealCue cues = _cues;
        _cues = RevealCue.None;
        return cues;
    }

    // Everything is shown, and the light of the last thing still comes in.
    private void Finish() => this.JumpTo(this.Timeline.RollingEnd);

    private void JumpTo(float time)
    {
        if (time > this.Elapsed)
        {
            _jumped = true;
            this.Elapsed = time;
        }
    }

    private void Leave() => _leaving = 0f;

    private void Next()
    {
        bool still = this.Timeline.Still;
        if (_waitingCount == 0)
        {
            this.Clear();
            return;
        }

        this.Begin(this.TakeWaiting(), still);
    }

    private RevealContent TakeWaiting()
    {
        RevealContent first = _waiting[0]!;
        for (int i = 1; i < _waitingCount; i++)
        {
            _waiting[i - 1] = _waiting[i];
        }

        _waiting[--_waitingCount] = null;
        return first;
    }

    private void Begin(RevealContent content, bool reduceMotion)
    {
        this.Rose = this.Content is null;
        this.Content = content;
        this.Timeline = new RevealTimeline(content.Prizes.Length, reduceMotion);
        this.Elapsed = 0f;
        this.Previous = -1f;
        this.Skipped = false;
        _stepped = -1f;
        _jumped = false;
        this.Shown++;
        _done = 0f;
        _leaving = -1f;
        _openedAt = null;
    }
}
