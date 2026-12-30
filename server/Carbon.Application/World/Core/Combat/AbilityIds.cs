// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Core.Combat;

/// <summary>The numbers of the cooldown slots every entity's tracker keeps.</summary>
internal static class AbilityIds
{
    /// <summary>The primary attack and tool swing.</summary>
    public const uint Attack = 1U;

    /// <summary>The action lock an active skill sets, so nothing is chained or swung until the cast ends.</summary>
    public const uint ActionLock = 2U;

    /// <summary>Potions and the other consumables.</summary>
    public const uint Consumable = 5U;

    /// <summary>The first skill slot: a skill's is <c>SkillBase + skillId</c>.</summary>
    public const uint SkillBase = 100U;

    /// <summary>Fireworks (ADR-109 D5).</summary>
    public const uint Firework = 250U;
}
