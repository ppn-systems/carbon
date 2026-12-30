// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Overlays.Plates;

/// <summary>
/// The place a plate holds among the ones it may take (<see cref="PlatePlaces"/>), and how long a better one has been
/// free. A plate stays where it is until its place is taken or a better one has been free for
/// <see cref="BetterSeconds"/>, so plates do not hop about in a crowd.
/// </summary>
/// <param name="Place">The place held.</param>
/// <param name="BetterFor">Seconds <paramref name="Waiting"/> has been free.</param>
/// <param name="Waiting">The better place waited for; another one starts the wait again.</param>
internal readonly record struct PlateSeat(PlatePlace Place, float BetterFor, PlatePlace Waiting = PlatePlace.None)
{
    /// <summary>Seconds a better place must be free before a plate goes to it.</summary>
    public const float BetterSeconds = 0.4f;

    /// <summary>A plate that held no place yet.</summary>
    public static PlateSeat None => new(PlatePlace.None, 0f);

    /// <summary>
    /// Gets the seat after <paramref name="dt"/> seconds. <paramref name="first"/> is the best place that is free now and
    /// <paramref name="keptFree"/> whether the place held is still free; the two flags say which of them lies on a face.
    /// </summary>
    public PlateSeat Next(PlatePlace first, bool keptFree, float dt, bool firstOnFace = false, bool keptOnFace = false)
    {
        if (first == PlatePlace.None)
        {
            return None;
        }

        if (this.Place == PlatePlace.None || !keptFree || first == this.Place)
        {
            return new PlateSeat(first, 0f);
        }

        if (PlatePlaces.Rank(first, firstOnFace) >= PlatePlaces.Rank(this.Place, keptOnFace))
        {
            return new PlateSeat(this.Place, 0f);
        }

        float waited = (first == this.Waiting ? this.BetterFor : 0f) + dt;
        return waited >= BetterSeconds ? new PlateSeat(first, 0f) : new PlateSeat(this.Place, waited, first);
    }
}
