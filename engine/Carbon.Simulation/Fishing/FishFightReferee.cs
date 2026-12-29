// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Simulation.Fishing;

/// <summary>
/// The pace a contest is held to (ADR-208 D5): steps may not run ahead of the time passed since the start, and a player
/// who falls too far behind it loses. So nobody pauses to think, and nobody lands a fish faster than the rule allows.
/// </summary>
public static class FishFightReferee
{
    /// <summary>How far the steps may run ahead of the time passed: half a second.</summary>
    public const int AheadSteps = FishFightRule.StepsPerSecond / 2;

    /// <summary>How far they may fall behind it: three seconds.</summary>
    public const int BehindSteps = FishFightRule.StepsPerSecond * 3;

    /// <summary>Takes a batch of <paramref name="count"/> steps beginning at step <paramref name="first"/>.</summary>
    /// <param name="setup">The contest.</param>
    /// <param name="state">Where it stands.</param>
    /// <param name="first">Steps the sender had taken before the batch.</param>
    /// <param name="count">Steps in the batch, at most 64.</param>
    /// <param name="held">One bit per step, the first in the lowest.</param>
    /// <param name="elapsed">Steps of time passed since the start.</param>
    public static FishBatchVerdict Take(FishFightSetup setup, ref FishFightState state, int first, int count, ulong held, long elapsed)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (first != state.Step)
        {
            return FishBatchVerdict.OutOfOrder;
        }

        if (first + count > elapsed + AheadSteps)
        {
            return FishBatchVerdict.TooEarly;
        }

        for (int i = 0; i < count && i < 64; i++)
        {
            FishFightRule.Step(setup, ref state, (held & (1UL << i)) != 0);
        }

        return FishBatchVerdict.Taken;
    }

    /// <summary>Gets whether the player has fallen too far behind the time passed.</summary>
    public static bool IsBehind(in FishFightState state, long elapsed) => elapsed - state.Step > BehindSteps;
}
