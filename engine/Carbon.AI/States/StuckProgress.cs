// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.AI.Components;
using Carbon.Simulation.ECS;

namespace Carbon.AI.States;

/// <summary>Counts the ticks an actor gets nowhere, and which side it tries to slip past on.</summary>
internal static class StuckProgress
{
    public static void Track(Vector2 position, Entity actor, ulong tickIndex, ref AiBrainComponent brain)
    {
        if (brain.LastProgressPosition == default && brain.StuckTicks == 0)
        {
            brain = brain with { LastProgressPosition = position };
            return;
        }

        if (Vector2.DistanceSquared(position, brain.LastProgressPosition) < 9f)
        {
            sbyte sign = brain.UnstuckStrafeSign;
            if (sign == 0)
            {
                sign = ((actor.Id + (int)(tickIndex / 40UL)) & 1) == 0 ? (sbyte)1 : (sbyte)-1;
            }
            else if (brain.StuckTicks > 0 && (brain.StuckTicks % 40) == 0)
            {
                sign = (sbyte)-sign;
            }

            brain = brain with
            {
                StuckTicks = (ushort)Math.Min(ushort.MaxValue, brain.StuckTicks + 1),
                UnstuckStrafeSign = sign,
            };
            return;
        }

        brain = brain with
        {
            LastProgressPosition = position,
            StuckTicks = 0,
            UnstuckStrafeSign = 0,
        };
    }
}
