// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>How the arriving figure stands this moment.</summary>
/// <param name="Offset">Where its feet are over the ground, from where it arrives.</param>
/// <param name="Lift">How high its feet are over that ground point.</param>
/// <param name="Scale">Stretch of the figure about its feet.</param>
/// <param name="Opacity">0 while it is not to be seen.</param>
/// <param name="Sink">Share of its height still under the ground, which hides it; negative lifts it past its place.</param>
/// <param name="Reveal">Share of its height that has filled in from the feet; 1 shows all of it.</param>
/// <param name="Shade">How far it is a dark shape, 0 to 1.</param>
/// <param name="Shadow">Size of its ground shadow over the usual one.</param>
public readonly record struct ArrivalFrame(
    Vector2 Offset,
    float Lift,
    Vector2 Scale,
    float Opacity,
    float Sink,
    float Reveal,
    float Shade,
    float Shadow)
{
    /// <summary>A figure that has arrived.</summary>
    public static ArrivalFrame Standing { get; } = new(Vector2.Zero, 0f, Vector2.One, 1f, 0f, 1f, 0f, 1f);

    /// <summary>A figure that is not there yet.</summary>
    public static ArrivalFrame Unseen { get; } = Standing with { Opacity = 0f, Shadow = 0f };
}
