// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Skills;

/// <summary>
/// Maps numeric skill identifiers (<c>1..64</c>) to <see cref="CharacterSkillMask"/> bits.
/// </summary>
public static class CharacterSkillMasks
{
    /// <summary>Returns the flag bit corresponding to <paramref name="skillId"/> (<c>1..64</c>).</summary>
    public static CharacterSkillMask BitForSkill(ushort skillId) =>
        skillId is >= 1 and <= 64 ? (CharacterSkillMask)(1UL << (skillId - 1)) : CharacterSkillMask.None;

    /// <summary>Returns whether <paramref name="skillId"/> is set inside <paramref name="mask"/>.</summary>
    public static bool HasSkill(CharacterSkillMask mask, ushort skillId)
    {
        CharacterSkillMask bit = BitForSkill(skillId);
        return bit != CharacterSkillMask.None && (mask & bit) == bit;
    }
}
