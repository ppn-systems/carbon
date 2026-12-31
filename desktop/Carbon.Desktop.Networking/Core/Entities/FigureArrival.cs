// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Desktop.Networking.Core.Entities;

/// <summary>The age of the arrival one figure is playing (see <see cref="ArrivalClock"/>).</summary>
internal sealed class FigureArrival(float seconds)
{
    // The frames' own age of the arrival while a capture holds it; negative until it does.
    private float _heldSeconds = -1f;

    /// <summary>Gets the age; infinity plays nothing.</summary>
    public float Seconds { get; private set; } = seconds;

    public void Advance(float frameSeconds) => this.Seconds += frameSeconds;

    /// <summary>Takes what the server last said of the actor.</summary>
    public void Told(MonsterRank rank, ActorVisualEffectMask effects) => this.Seconds = ArrivalClock.Told(this.Seconds, rank, effects);

    /// <summary>Goes on from <paramref name="earlier"/>: a spawn that is sent again restarts nothing.</summary>
    public void GoOnFrom(FigureArrival earlier, MonsterRank rank, ActorVisualEffectMask effects) =>
        this.Seconds = ArrivalClock.Told(earlier.Seconds, rank, effects);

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
