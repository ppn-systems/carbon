// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.App.Networking.Core.Entities;

/// <summary>The age of the arrival one figure is playing (see <see cref="ArrivalClock"/>), and of its coming out of hiding.</summary>
internal sealed class FigureArrival(float seconds)
{
    // The frames' own age of the arrival while a capture holds it; negative until it does.
    private float _heldSeconds = -1f;

    /// <summary>Gets the age; infinity plays nothing.</summary>
    public float Seconds { get; private set; } = seconds;

    // Whether the server last said it lies hidden.
    private bool _hidden;

    /// <summary>Gets the seconds since it began to show itself out of hiding (ADR-227 D10); infinity plays nothing.</summary>
    public float EmergeSeconds { get; private set; } = float.PositiveInfinity;

    public void Advance(float frameSeconds)
    {
        this.Seconds += frameSeconds;
        this.EmergeSeconds += frameSeconds;
    }

    /// <summary>Takes what the server last said of the actor.</summary>
    public void Told(MonsterRank rank, ActorVisualEffectMask effects)
    {
        this.Seconds = ArrivalClock.Told(this.Seconds, rank, effects);
        bool hidden = (effects & ActorVisualEffectMask.Hidden) != 0;
        if (hidden != _hidden)
        {
            this.EmergeSeconds = hidden ? float.PositiveInfinity : 0f;
            _hidden = hidden;
        }
    }

    /// <summary>The clocks of an actor first seen with <paramref name="effects"/>.</summary>
    public static FigureArrival FirstSeen(ActorVisualEffectMask effects) =>
        new(ArrivalClock.Start(effects)) { _hidden = (effects & ActorVisualEffectMask.Hidden) != 0 };

    /// <summary>Goes on from <paramref name="earlier"/>: a spawn that is sent again restarts nothing.</summary>
    public void GoOnFrom(FigureArrival earlier, MonsterRank rank, ActorVisualEffectMask effects)
    {
        this.Seconds = earlier.Seconds;
        this.EmergeSeconds = earlier.EmergeSeconds;
        _hidden = earlier._hidden;
        this.Told(rank, effects);
    }

    /// <summary>Holds the arrival to the frames of a capture: each call is <paramref name="step"/> seconds of it.</summary>
    public void Hold(float step)
    {
        if (float.IsFinite(this.Seconds))
        {
            _heldSeconds = _heldSeconds < 0f ? 0f : _heldSeconds + step;
            this.Seconds = _heldSeconds;
        }
    }
}
