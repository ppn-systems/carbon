// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Primitives.Time;

/// <summary>
/// Seconds as ticks of the simulation: the product of a duration and a tick rate, one method for each way it is rounded.
/// A float duration is multiplied and rounded as a float, a double one as a double.
/// </summary>
public static class SimulationTicks
{
    /// <summary>The ticks in a whole number of seconds.</summary>
    public static ulong Whole(ulong seconds, ulong tickRate) => seconds * tickRate;

    /// <summary>The ticks in <paramref name="seconds"/>, a part of a tick cut off.</summary>
    public static ulong CutOff(float seconds, float tickRate) => (ulong)(seconds * tickRate);

    /// <summary>The ticks in <paramref name="seconds"/>, a part of a tick counted as a whole one.</summary>
    public static float RoundedUp(float seconds, float tickRate) => MathF.Ceiling(seconds * tickRate);

    /// <summary>The ticks in <paramref name="seconds"/>, to the nearest tick, a half to the even one.</summary>
    public static float Nearest(float seconds, float tickRate) => MathF.Round(seconds * tickRate);

    /// <summary>The ticks in <paramref name="seconds"/>, to the nearest tick, a half to the even one.</summary>
    public static double Nearest(double seconds, double tickRate) => System.Math.Round(seconds * tickRate);

    /// <summary>The ticks in <paramref name="seconds"/> with their part of a tick, for a caller that rounds with a tolerance.</summary>
    public static float Unrounded(float seconds, float tickRate) => seconds * tickRate;

    /// <summary>The ticks in <paramref name="seconds"/> with their part of a tick, for a caller that rounds with a tolerance.</summary>
    public static double Unrounded(double seconds, double tickRate) => seconds * tickRate;
}
