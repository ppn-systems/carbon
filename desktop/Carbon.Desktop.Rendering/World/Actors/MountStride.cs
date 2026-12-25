// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>When and how strong the weight of an animal shows as it starts, stops and lands. A pure function of time.</summary>
internal static class MountStride
{
    /// <summary>Seconds the body sinks as the animal starts.</summary>
    public const float StartSeconds = 0.12f;

    /// <summary>Seconds the front legs brace as it stops.</summary>
    public const float StopSeconds = 0.18f;

    /// <summary>Phase of the gallop at which the hind pair lands.</summary>
    public const float HindLanding = 0f;

    /// <summary>Phase of the gallop at which the front pair lands.</summary>
    public const float FrontLanding = 0.3f;

    /// <summary>Share of the gallop cycle the dust of a landing lasts.</summary>
    private const float DustShare = 0.18f;

    /// <summary>Gets how far the body sinks, 0 to 1, <paramref name="since"/> seconds after it started.</summary>
    public static float Sink(float since) => Pulse(since, StartSeconds);

    /// <summary>Gets how hard the front legs brace, 0 to 1, <paramref name="since"/> seconds after it stopped.</summary>
    public static float Brace(float since) => Pulse(since, StopSeconds);

    /// <summary>Gets the age of a landing's dust, 0 to 1, or a negative number when there is none.</summary>
    /// <param name="phase">Phase of the gallop cycle.</param>
    /// <param name="landing">Phase at which the pair lands.</param>
    public static float DustAge(float phase, float landing)
    {
        float since = phase - landing;
        since -= MathF.Floor(since);
        return since < DustShare ? since / DustShare : -1f;
    }

    private static float Pulse(float since, float length) =>
        since >= 0f && since < length ? MathF.Sin(MathF.PI * since / length) : 0f;
}
