// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Rendering.Hud.PlayerTrade;

/// <summary>
/// A marquee for names too long for their box (ADR-059 trade notice): the visible window of characters slides one
/// character every <see cref="StepSeconds"/>, pausing at both ends. Pure and allocation-free: the caller slices the text.
/// </summary>
public static class MarqueeText
{
    /// <summary>Seconds per character step.</summary>
    public const float StepSeconds = 0.22f;

    /// <summary>Steps the marquee rests at each end.</summary>
    public const int PauseSteps = 6;

    /// <summary>Gets the slice of <paramref name="text"/> to draw at <paramref name="time"/>.</summary>
    /// <param name="text">The full text.</param>
    /// <param name="fits">How many characters fit in the box (from the measured width).</param>
    /// <param name="time">Seconds since the marquee started.</param>
    /// <returns>The start and length of the visible slice (the whole text when it fits).</returns>
    public static (int Start, int Length) Window(string text, int fits, float time)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (fits <= 0)
        {
            return (0, 0);
        }

        if (text.Length <= fits)
        {
            return (0, text.Length);
        }

        int travel = text.Length - fits;
        int cycle = (2 * PauseSteps) + (2 * travel);
        int step = (int)MathF.Floor(MathF.Max(0f, time) / StepSeconds) % cycle;
        int start = step < PauseSteps ? 0
            : step < PauseSteps + travel ? step - PauseSteps
            : step < (2 * PauseSteps) + travel ? travel
            : travel - (step - (2 * PauseSteps) - travel);
        return (Math.Clamp(start, 0, travel), fits);
    }
}
