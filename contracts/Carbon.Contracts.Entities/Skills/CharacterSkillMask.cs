// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Contracts.Entities.Skills;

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

    /// <summary>Skill ID 4 (Earthshatter Slam) unlocked.</summary>
    EarthshatterSlam = 1UL << 3,

    /// <summary>Skill ID 5 (Shadow Lunge) unlocked.</summary>
    ShadowDash = 1UL << 4,

    /// <summary>Skill ID 6 (Venom Volley) unlocked.</summary>
    VenomVolley = 1UL << 5,

    /// <summary>Skill ID 7 (Flame Burst) unlocked.</summary>
    FlameBurst = 1UL << 6,

    /// <summary>Skill ID 8 (Thunderstrike) unlocked.</summary>
    Thunderstrike = 1UL << 7,

    /// <summary>Skill ID 9 (Iron Aegis) unlocked.</summary>
    IronAegis = 1UL << 8,
}
