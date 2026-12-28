// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Contracts.Common.Characters;

/// <summary>
/// Persistent bitmask traits tracking character lifecycle, progression unlocks, and gameplay toggles.
/// </summary>
[Flags]
public enum CharacterTraits : ulong
{
    /// <summary>No traits set.</summary>
    None = 0UL,

    /// <summary>Indicates starter class gear and hotbar items were granted.</summary>
    StarterLoadoutGranted = 1UL << 0,

    /// <summary>Indicates starter onboarding guidance has been completed.</summary>
    TutorialCompleted = 1UL << 1,

    /// <summary>Indicates PvP combat participation is enabled.</summary>
    PvpEnabled = 1UL << 2,

    /// <summary>Indicates blacksmith forge crafting access is unlocked.</summary>
    ForgeUnlocked = 1UL << 3,

    // 1UL << 4 is retired (ClassAdvanced, the class gate of skills). Do not reuse it (ADR-038).

    /// <summary>Indicates Creative Mode privileges: unlimited item catalog, invulnerability, free instant building, and flight eligibility (ADR-078).</summary>
    CreativeMode = 1UL << 5,

    /// <summary>Indicates Creative Flight and terrain/entity no-clip locomotion is currently active (ADR-078).</summary>
    CreativeFlying = 1UL << 6,

    /// <summary>
    /// Made after the first hero of a household (ADR-204): the hero without it is the one whose owner id the household's
    /// things are recorded under.
    /// </summary>
    LaterHero = 1UL << 7,
}
