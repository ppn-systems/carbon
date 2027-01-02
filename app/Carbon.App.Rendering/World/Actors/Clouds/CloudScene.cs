// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.App.Rendering.World.Actors.Clouds;

/// <summary>What is drawn of one cloud this frame.</summary>
/// <param name="Key">The figure on it.</param>
/// <param name="Soles">Where its soles stand.</param>
/// <param name="Presence">How far it has gathered, 0 for no cloud.</param>
/// <param name="Attached">Whether the figure still flies on it.</param>
internal readonly record struct CloudScene(ulong Key, Vector2 Soles, float Presence, bool Attached)
{
    /// <summary>Gets the way the tail is drawn out, 1 long at cruise; it swings round on a turn.</summary>
    public Vector2 Stretch { get; init; }

    /// <summary>Gets how far the cloud tips into a turn, in rows a cell.</summary>
    public float Bank { get; init; }

    /// <summary>Gets the clock of its slow motions.</summary>
    public float Breath { get; init; }

    /// <summary>Gets the seconds since the flight began, or since it ended when no longer <see cref="Attached"/>.</summary>
    public float Age { get; init; }

    /// <summary>Gets how far down the take-off has dipped the figure and its cloud.</summary>
    public float Dip { get; init; }

    /// <summary>Gets the seconds since a sharp turn or a stop threw a puff; negative for none.</summary>
    public float GustAge { get; init; }

    /// <summary>Gets the way that puff was thrown.</summary>
    public Vector2 GustWay { get; init; }

    /// <summary>Gets whether motion is reduced.</summary>
    public bool Still { get; init; }

    /// <summary>Gets whether the Low preset draws it.</summary>
    public bool Plain { get; init; }

    /// <summary>Gets the light it stands in.</summary>
    public CloudLight Light { get; init; }

    /// <summary>Gets the puffs broken off behind it.</summary>
    public WispTrail Wisps { get; init; }

    /// <summary>Gets the animation clock.</summary>
    public float Time { get; init; }

    /// <summary>Gets whether anything is drawn.</summary>
    public bool Shows => this.Presence > 0f;
}
