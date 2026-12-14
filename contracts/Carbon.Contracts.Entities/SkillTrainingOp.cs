// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities;

/// <summary>
/// Operations supported by <see cref="C2S.SkillTrainingRequest"/> at a Skill Master NPC (ADR-080).
/// </summary>
public enum SkillTrainingOp : byte
{
    /// <summary>Begin timed training of the next rank by spending Potential (TN).</summary>
    Start = 0,

    /// <summary>Complete the currently active timed training immediately by spending Diamonds.</summary>
    SkipWithDiamonds = 1,

    /// <summary>Cancel the currently active timed training.</summary>
    Cancel = 2,
}
