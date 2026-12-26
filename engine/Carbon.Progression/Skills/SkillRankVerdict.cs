// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Progression.Skills;

/// <summary>Whether a hero may have the next rank of a skill, and if not, what stands against it.</summary>
public enum SkillRankVerdict
{
    /// <summary>The next rank is open to the hero.</summary>
    Met,

    /// <summary>The skill is at its highest rank.</summary>
    HighestRank,

    /// <summary>The training table has no numbers for the next rank.</summary>
    NotListed,

    /// <summary>The next rank asks for more Power than the hero has.</summary>
    NeedsPower,
}
