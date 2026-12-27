// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Attacks;

namespace Carbon.Combat.Attacks;

/// <summary>Which phase of an attack comes next and how long it lasts.</summary>
public static class AttackTimeline
{
    /// <summary>
    /// Moves <paramref name="state"/> to the start of the next phase its profile gives any ticks, or to
    /// <see cref="AttackPhase.None"/> when the attack is over.
    /// </summary>
    public static AttackStateComponent Advance(in AttackStateComponent state, in AttackProfile profile)
    {
        AttackPhase next = state.Phase;
        uint duration = 0;
        while (next != AttackPhase.Recovery && duration == 0)
        {
            next = next == AttackPhase.None ? AttackPhase.Windup : (AttackPhase)((byte)next + 1);
            duration = profile.GetPhaseTicks(next);
        }

        return state with
        {
            Phase = duration == 0 ? AttackPhase.None : next,
            PhaseElapsedTicks = 0,
            PhaseDurationTicks = duration
        };
    }
}
