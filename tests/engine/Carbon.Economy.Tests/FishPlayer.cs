// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Random;
using Carbon.Simulation.Fishing;

namespace Carbon.Economy.Tests;

/// <summary>
/// A simple player of the contest, as slow as a person: it sees the fish a quarter of a second late, holds while the fish
/// is above where its zone is heading, cannot change its grip faster than a finger does, and aims a little off. Some
/// tries go better than others: how late and how far off is drawn for each.
/// </summary>
internal static class FishPlayer
{
    private const int QuickestReaction = 6;
    private const int SlowestReaction = 11;
    private const int GripSteps = 3;
    private const int AimSteps = 20;
    private const int LeastAimError = 300;
    private const int MostAimError = 1000;
    private const int LookAhead = 4;

    public static FishFightState Play(FishFightSetup setup, ref DeterministicRandom random)
    {
        FishFightState state = FishFightRule.Start(setup);
        int reaction = QuickestReaction + (int)(random.NextFloat() * (SlowestReaction - QuickestReaction + 1));
        float error = float.Lerp(LeastAimError, MostAimError, random.NextFloat());
        Span<int> seen = stackalloc int[reaction];
        seen.Fill(state.Mark);
        bool held = false;
        int changed = -GripSteps;
        int aim = 0;
        while (state.Outcome == FishFightOutcome.Running)
        {
            if (state.Step % AimSteps == 0)
            {
                aim = (int)((random.NextFloat() - 0.5f) * 2f * error);
            }

            int mark = seen[state.Step % reaction];
            seen[state.Step % reaction] = state.Mark;
            bool wants = mark + aim > state.Zone + (setup.ZoneSize / 2) + (state.Speed * LookAhead);
            if (wants != held && state.Step - changed >= GripSteps)
            {
                held = wants;
                changed = state.Step;
            }

            FishFightRule.Step(setup, ref state, held);
        }

        return state;
    }
}
