// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Contracts.Entities;

/// <summary>
/// Bitmask indicating unlocked character skills (supports up to 64 skill IDs directly in a single scalar).
/// </summary>
[Flags]
public enum CharacterSkillMask : ulong
{
    /// <summary>No active skills unlocked.</summary>
    None = 0UL,

    /// <summary>Skill ID 1 (Whirlwind) unlocked.</summary>
    Whirlwind = 1UL << 0,

    /// <summary>Skill ID 2 (Arcane Nova) unlocked.</summary>
    ArcaneNova = 1UL << 1,

    /// <summary>Skill ID 3 (Vital Surge) unlocked.</summary>
    VitalSurge = 1UL << 2,
}
