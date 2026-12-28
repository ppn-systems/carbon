// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Primitives.Random;
using Carbon.Simulation.Fishing;

namespace Carbon.Economy.Fishing;

/// <summary>
/// Draws the contest of one fish on one rod (ADR-208 D4, D6). The server alone runs it and sends what it drew, not the
/// fish or the stream it drew from. The moves do follow the fish's difficulty and temperament, so whoever reads them can
/// guess at both.
/// </summary>
public static class FishFightPath
{
    /// <summary>The most moves a contest is given.</summary>
    public const int MaxMoves = 160;

    private const int OpeningSteps = FishFightRule.StepsPerSecond * 4 / 5;
    private const int ShortestMove = 6;
    private const int Margin = 300;
    private const int FreeDraws = 6;

    /// <summary>
    /// Draws the start of a contest and every move the mark will make in it. A contest that could be won by leaving the
    /// action alone, or by never letting go of it, is drawn again; after a few such draws the mark is kept out of reach
    /// of a zone that rests at either end, so neither ever wins.
    /// </summary>
    public static FishFightSetup Draw(FishingTable table, in FishingRod rod, in FishSpec fish, ref DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(table);
        for (int draw = 0; draw < FreeDraws; draw++)
        {
            FishFightSetup setup = DrawWithin(table, in rod, in fish, ref random, Margin, FishFightRule.Track - Margin);
            if (!IsWonWithoutPlaying(setup, held: false) && !IsWonWithoutPlaying(setup, held: true))
            {
                return setup;
            }
        }

        return DrawOutOfReach(table, in rod, in fish, ref random);
    }

    // The draw of last resort, not played through: the mark leaves the reach of a zone resting at either end for good.
    internal static FishFightSetup DrawOutOfReach(
        FishingTable table, in FishingRod rod, in FishSpec fish, ref DeterministicRandom random) =>
        DrawWithin(table, in rod, in fish, ref random, rod.ZoneSize + 1, FishFightRule.Track - rod.ZoneSize - 1);

    private static bool IsWonWithoutPlaying(FishFightSetup setup, bool held)
    {
        FishFightState state = FishFightRule.Start(setup);
        while (state.Outcome == FishFightOutcome.Running)
        {
            FishFightRule.Step(setup, ref state, held);
        }

        return state.Outcome == FishFightOutcome.Landed;
    }

    private static FishFightSetup DrawWithin(
        FishingTable table, in FishingRod rod, in FishSpec fish, ref DeterministicRandom random, int lowest, int highest)
    {
        FishFightSetup rules = table.FightRules;
        int zone = rod.ZoneSize;
        int start = zone / 2;

        // 0 for the easiest fish, 1 for the hardest.
        float hard = (fish.Difficulty - 1) / 99f;
        float travel = float.Lerp(0.14f, 0.55f, hard) * FishFightRule.Track;
        float speed = float.Lerp(0.14f, 0.62f, hard) * FishFightRule.Track / FishFightRule.StepsPerSecond;
        float rest = float.Lerp(1.3f, 0.2f, hard) * FishFightRule.StepsPerSecond;
        (float far, float fast, float still) = fish.Temperament switch
        {
            FishTemperament.Calm => (0.75f, 0.75f, 1.35f),
            FishTemperament.Darting => (0.85f, 1.5f, 1.25f),
            FishTemperament.Wild => (1.15f, 1.1f, 0.6f),
            FishTemperament.Diving or FishTemperament.Rising or _ => (1f, 1f, 1f),
        };

        Span<FishMove> moves = stackalloc FishMove[MaxMoves];
        moves[0] = new FishMove((ushort)start, OpeningSteps);
        int count = 1;
        int at = start;
        int steps = OpeningSteps;
        while (count + 1 < MaxMoves && steps < rules.MaxSteps)
        {
            bool up = IsUpward(fish.Temperament, at, random.NextFloat());
            float distance = travel * far * float.Lerp(0.6f, 1.3f, random.NextFloat());
            float pace = speed * fast;
            if (fish.Temperament is FishTemperament.Diving or FishTemperament.Rising)
            {
                pace *= up == (fish.Temperament == FishTemperament.Rising) ? 1.45f : 0.65f;
            }

            int target = at + (int)(up ? distance : -distance);
            if (target < lowest || target > highest)
            {
                target = at - (int)(up ? distance : -distance);
            }

            target = Math.Clamp(target, lowest, highest);
            int taken = Math.Max(ShortestMove, (int)(Math.Abs(target - at) / pace));
            int held = Math.Max(1, (int)(rest * still * float.Lerp(0.5f, 1.5f, random.NextFloat())));
            moves[count++] = new FishMove((ushort)target, (ushort)taken);
            moves[count++] = new FishMove((ushort)target, (ushort)held);
            at = target;
            steps += taken + held;
        }

        return rules with { ZoneSize = zone, MarkStart = start, Moves = moves[..count].ToArray() };
    }

    // A diver keeps low and a riser high; the others turn away from the end they are near.
    private static bool IsUpward(FishTemperament temperament, int at, float roll) => temperament switch
    {
        FishTemperament.Diving => at < FishFightRule.Track / 5 || (at < FishFightRule.Track / 2 && roll < 0.5f) || roll < 0.2f,
        FishTemperament.Rising => !(at > FishFightRule.Track * 4 / 5 || (at > FishFightRule.Track / 2 && roll < 0.5f) || roll < 0.2f),
        FishTemperament.Calm or FishTemperament.Darting or FishTemperament.Wild or _ => roll > (float)at / FishFightRule.Track,
    };
}
