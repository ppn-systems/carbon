// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Config;

namespace Carbon.Progression.Skills;

/// <summary>
/// May this hero have the next rank of this skill (ADR-080): its highest rank, the numbers of its training tier and the
/// Power they ask for, which creative mode does without. The server and the client ask here; what else each way to the
/// rank wants (race, a running training, Potential, scrolls) stays with its caller.
/// </summary>
public static class SkillRankRequirement
{
    /// <summary>Answers for a hero who holds <paramref name="rank"/> of <paramref name="skill"/>.</summary>
    /// <param name="training">The training table, or <see langword="null"/> while none is synced.</param>
    /// <param name="skill">The skill.</param>
    /// <param name="rank">The rank the hero holds (0 = not learned).</param>
    /// <param name="power">The hero's Power.</param>
    /// <param name="creative">Whether the hero is in creative mode.</param>
    public static SkillRankCheck Check(SkillTrainingConfig? training, SkillDefinition skill, byte rank, ulong power, bool creative)
    {
        ArgumentNullException.ThrowIfNull(skill);
        if (rank >= skill.MaxRank)
        {
            return new SkillRankCheck(SkillRankVerdict.HighestRank);
        }

        byte next = (byte)(rank + 1);
        if (training is null ||
            !training.TryGetScaled(next, skill.TrainingTier, out ulong required, out ulong potential, out int seconds, out _, out int scrolls))
        {
            return new SkillRankCheck(SkillRankVerdict.NotListed);
        }

        SkillRankVerdict verdict = creative || power >= required ? SkillRankVerdict.Met : SkillRankVerdict.NeedsPower;
        return new SkillRankCheck(verdict, next, required, potential, seconds, scrolls);
    }
}
