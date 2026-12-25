// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// The place a plate holds among the ones it may take (<see cref="PlatePlaces"/>), and how long a better one has been
/// free. A plate stays where it is until its place is taken or a better one has been free for
/// <see cref="BetterSeconds"/>, so plates do not hop about in a crowd.
/// </summary>
/// <param name="Place">The place held.</param>
/// <param name="BetterFor">Seconds a better place has been free.</param>
internal readonly record struct PlateSeat(PlatePlace Place, float BetterFor)
{
    /// <summary>Seconds a better place must be free before a plate goes to it.</summary>
    public const float BetterSeconds = 0.4f;

    /// <summary>A plate that held no place yet.</summary>
    public static PlateSeat None => new(PlatePlace.None, 0f);

    /// <summary>
    /// Gets the seat after <paramref name="dt"/> seconds. <paramref name="first"/> is the best place that is free now and
    /// <paramref name="keptFree"/> whether the place held is still free.
    /// </summary>
    public PlateSeat Next(PlatePlace first, bool keptFree, float dt)
    {
        if (first == PlatePlace.None)
        {
            return None;
        }

        if (this.Place == PlatePlace.None || !keptFree || first == this.Place)
        {
            return new PlateSeat(first, 0f);
        }

        if (first > this.Place)
        {
            return this with { BetterFor = 0f };
        }

        float waited = this.BetterFor + dt;
        return waited >= BetterSeconds ? new PlateSeat(first, 0f) : this with { BetterFor = waited };
    }
}
