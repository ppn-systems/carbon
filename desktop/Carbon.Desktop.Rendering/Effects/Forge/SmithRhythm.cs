// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>How the hammer works before an answer plays: how long one swing takes and how many it makes.</summary>
/// <param name="Period">Seconds of one swing.</param>
/// <param name="Blows">Swings before an answer plays.</param>
internal readonly record struct SmithRhythm(float Period, int Blows)
{
    /// <summary>Gets the work of one attempt: three slow blows.</summary>
    public static SmithRhythm Single => new(0.3f, 3);

    /// <summary>Gets the seconds of work before an answer plays.</summary>
    public float Duration => this.Period * this.Blows;

    /// <summary>
    /// Gets the work of a series of at most <paramref name="attempts"/> attempts: a quicker volley with more blows the more
    /// are asked for, and never longer than two seconds (ADR-197 D4).
    /// </summary>
    public static SmithRhythm Of(int attempts) =>
        attempts <= 1 ? Single : attempts <= 10 ? new SmithRhythm(0.2f, 6) : new SmithRhythm(0.16f, 10);
}
