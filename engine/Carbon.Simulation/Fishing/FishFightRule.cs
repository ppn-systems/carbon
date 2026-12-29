// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Simulation.Fishing;

/// <summary>
/// The one rule of a fishing contest (ADR-208), run by the server that judges it and by the client that draws it: a start
/// and one bit per step, whether the primary action is held. It works in integers alone, so both sides reach the same end
/// on any machine, and it allocates nothing.
/// </summary>
public static class FishFightRule
{
    /// <summary>Steps of a contest in one second.</summary>
    public const int StepsPerSecond = 30;

    /// <summary>The height of the track.</summary>
    public const int Track = 10_000;

    /// <summary>A full gauge.</summary>
    public const int Full = 10_000;

    // A zone slower than this many steps of falling lands without bouncing, so it comes to rest.
    private const int RestingFalls = 3;

    /// <summary>Gets the contest before its first step.</summary>
    public static FishFightState Start(FishFightSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return new FishFightState { Mark = setup.MarkStart, MoveFrom = setup.MarkStart, Gauge = setup.GaugeStart };
    }

    /// <summary>Gets whether the zone covers the mark.</summary>
    public static bool Covers(FishFightSetup setup, in FishFightState state)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return state.Mark >= state.Zone && state.Mark <= state.Zone + setup.ZoneSize;
    }

    /// <summary>Takes one step. A decided contest does not change.</summary>
    public static void Step(FishFightSetup setup, ref FishFightState state, bool held)
    {
        ArgumentNullException.ThrowIfNull(setup);
        if (state.Outcome != FishFightOutcome.Running)
        {
            return;
        }

        state.Step++;
        MoveZone(setup, ref state, held);
        MoveMark(setup.Moves.Span, ref state);

        if (Covers(setup, in state))
        {
            state.Gauge = Math.Min(Full, state.Gauge + setup.Fill);
        }
        else
        {
            state.HasSlipped = true;
            if (state.Step > setup.GraceSteps)
            {
                state.Gauge = Math.Max(0, state.Gauge - setup.Drain);
            }
        }

        state.Outcome = state.Gauge >= Full ? FishFightOutcome.Landed
            : state.Gauge <= 0 || state.Step >= setup.MaxSteps ? FishFightOutcome.Lost
            : FishFightOutcome.Running;
    }

    private static void MoveZone(FishFightSetup setup, ref FishFightState state, bool held)
    {
        state.Speed = held ? Math.Min(setup.TopSpeed, state.Speed + setup.Rise) : Math.Max(-setup.TopSpeed, state.Speed - setup.Fall);
        state.Zone += state.Speed;
        int top = Track - setup.ZoneSize;
        if (state.Zone <= 0)
        {
            state.Zone = 0;
            if (state.Speed < 0)
            {
                state.Speed = state.Speed < -RestingFalls * setup.Fall ? -state.Speed * setup.Bounce / 1000 : 0;
            }
        }
        else if (state.Zone >= top)
        {
            state.Zone = top;
            state.Speed = Math.Min(0, state.Speed);
        }
    }

    // Eased in and out: from + distance * (3t² - 2t³), in whole numbers.
    private static void MoveMark(ReadOnlySpan<FishMove> moves, ref FishFightState state)
    {
        if (state.Move >= moves.Length)
        {
            return;
        }

        FishMove move = moves[state.Move];
        long steps = Math.Max(1, (int)move.Steps);
        long taken = ++state.MoveStep;
        state.Mark = state.MoveFrom + (int)((move.Target - state.MoveFrom) * taken * taken * ((3 * steps) - (2 * taken)) / (steps * steps * steps));
        if (taken >= steps)
        {
            state.Move++;
            state.MoveStep = 0;
            state.MoveFrom = state.Mark;
        }
    }
}
