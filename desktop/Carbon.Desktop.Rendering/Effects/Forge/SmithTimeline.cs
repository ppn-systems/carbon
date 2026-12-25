// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>Where the smithy's work stands.</summary>
internal enum SmithPhase : byte
{
    Idle = 0,
    Working = 1,
    Resolved = 2,
}

/// <summary>What one step of the timeline passed: the blows that fell and whether the answer started to play.</summary>
[Flags]
internal enum SmithBeats : byte
{
    None = 0,
    Blow = 1,
    Resolved = 2,
}

/// <summary>
/// The phases and the time of a piece of smithing, and nothing of its picture (ADR-024, ADR-028): the hammer works while
/// the server decides, the answer plays once the blows are done, and a lost answer lets go after a while. It only holds
/// the answer it is given; it never decides one.
/// </summary>
/// <typeparam name="TResult">The server's answer.</typeparam>
internal sealed class SmithTimeline<TResult>
    where TResult : struct
{
    /// <summary>Seconds of one hammer swing.</summary>
    public const float BlowPeriod = 0.3f;

    /// <summary>Seconds of work before an answer plays: three blows.</summary>
    public const float WorkDuration = BlowPeriod * 3f;

    /// <summary>Seconds the work waits for an answer before it lets go.</summary>
    public const float MaxWait = 6f;

    private readonly float _resultDuration;
    private TResult _pending;
    private bool _hasPending;
    private uint _seenSerial;
    private bool _serialSeen;
    private bool _frozen;

    public SmithTimeline(float resultDuration) => _resultDuration = resultDuration;

    public SmithPhase Phase { get; private set; }

    /// <summary>Gets the seconds spent in the current phase.</summary>
    public float Time { get; private set; }

    /// <summary>Gets the answer playing, or the last one played.</summary>
    public TResult Result { get; private set; }

    /// <summary>Gets whether the phase was set for a screenshot rather than by the server.</summary>
    public bool IsPreview { get; private set; }

    public void Begin()
    {
        this.Phase = SmithPhase.Working;
        this.Time = 0f;
        this.IsPreview = false;
        _hasPending = false;
        _frozen = false;
    }

    /// <summary>Puts the timeline at <paramref name="seconds"/> of a phase; with <paramref name="freeze"/> it stays there.</summary>
    public void Preview(SmithPhase phase, TResult result, float seconds, bool freeze)
    {
        this.Phase = phase;
        this.Result = result;
        this.Time = MathF.Max(0f, seconds);
        this.IsPreview = true;
        _hasPending = false;
        _frozen = freeze;
    }

    /// <summary>
    /// Takes the server's answer and advances the time. A first call only learns the serial, so an answer from before is
    /// not played again. <paramref name="playUnasked"/> plays an answer that arrives while nothing works.
    /// </summary>
    public SmithBeats Update(float dt, uint serial, TResult latest, bool playUnasked)
    {
        SmithBeats beats = SmithBeats.None;
        if (!_serialSeen)
        {
            _seenSerial = serial;
            _serialSeen = true;
        }
        else if (serial != _seenSerial)
        {
            _seenSerial = serial;
            if (this.Phase == SmithPhase.Working && this.Time < WorkDuration)
            {
                _pending = latest;
                _hasPending = true;
            }
            else if (this.Phase == SmithPhase.Working || playUnasked)
            {
                this.Resolve(latest);
                beats |= SmithBeats.Resolved;
            }
        }

        if (_frozen || this.Phase == SmithPhase.Idle)
        {
            return beats;
        }

        float previous = this.Time;
        this.Time += MathF.Max(0f, dt);
        if (this.Phase == SmithPhase.Working)
        {
            if ((int)(this.Time / BlowPeriod) > (int)(previous / BlowPeriod))
            {
                beats |= SmithBeats.Blow;
            }

            if (_hasPending && this.Time >= WorkDuration)
            {
                this.Resolve(_pending);
                beats |= SmithBeats.Resolved;
            }
            else if (this.Time > MaxWait)
            {
                this.Phase = SmithPhase.Idle;
            }
        }
        else if (this.Time >= _resultDuration)
        {
            this.Phase = SmithPhase.Idle;
        }

        return beats;
    }

    private void Resolve(TResult result)
    {
        this.Phase = SmithPhase.Resolved;
        this.Result = result;
        this.Time = 0f;
        _hasPending = false;
    }
}
