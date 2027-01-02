// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.App.VectorArt.Rendering.Rigs;

/// <summary>
/// How slit eyes in the dark stand at a moment: open for a few seconds, shut slowly, then open again a little elsewhere.
/// </summary>
/// <param name="Share">How far they are open, 0 to 1.</param>
/// <param name="Shift">Where they are, in design units from the head's own place.</param>
internal readonly record struct SlitBlink(float Share, Vector2 Shift)
{
    private const float Period = 5.2f;
    private const float CloseFrom = 3.9f;
    private const float ShutFrom = 4.6f;
    private const float OpensFrom = 4.95f;

    /// <summary>Gets the eyes open where the head carries them.</summary>
    public static SlitBlink Open => new(1f, Vector2.Zero);

    /// <summary>Gets the eyes at <paramref name="time"/> seconds.</summary>
    public static SlitBlink At(float time)
    {
        float into = time % Period;
        float share = into < CloseFrom ? 1f
            : into < ShutFrom ? 1f - ((into - CloseFrom) / (ShutFrom - CloseFrom))
            : into < OpensFrom ? 0f
            : (into - OpensFrom) / (Period - OpensFrom);

        // The place changes while they are shut.
        int place = (int)((time + (Period - ShutFrom)) / Period) % 5;
        Vector2 shift = place switch
        {
            1 => new Vector2(-3.5f, 2f),
            2 => new Vector2(3f, -2f),
            3 => new Vector2(-2f, -3f),
            4 => new Vector2(3.5f, 1.5f),
            _ => Vector2.Zero,
        };
        return new SlitBlink(Math.Clamp(share, 0f, 1f), shift);
    }
}
