// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.App.Rendering.World.Actors.Clouds;

/// <summary>The cloud under one figure this frame.</summary>
/// <param name="Key">The figure.</param>
/// <param name="Soles">Where the soles of the figure stand.</param>
/// <param name="Presence">How far the cloud has gathered, 0 (none) to 1.</param>
/// <param name="Attached">Whether the figure flies, so that the front of the cloud lies over its soles.</param>
internal readonly record struct CloudScene(ulong Key, Vector2 Soles, float Presence, bool Attached)
{
    /// <summary>Gets the way the cloud trails, against the flight, each part -1 to 1.</summary>
    public Vector2 Stretch { get; init; }

    /// <summary>Gets the cells the body lies behind the figure on a turn.</summary>
    public Vector2 Lag { get; init; }

    /// <summary>Gets the seconds the cloud breathes at; 0 for a still one.</summary>
    public float Breath { get; init; }

    /// <summary>Gets whether motion is reduced: the cloud is whole and only fades.</summary>
    public bool Still { get; init; }

    public bool Plain { get; init; }

    public WispTrail Wisps { get; init; }

    /// <summary>Gets the clock the wisps age by.</summary>
    public float Time { get; init; }

    /// <summary>Gets whether anything is to be drawn.</summary>
    public bool Shows => this.Presence > 0f;
}
