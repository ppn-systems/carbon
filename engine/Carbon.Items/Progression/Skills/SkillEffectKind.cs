// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Progression.Skills;

/// <summary>Execution behavior kind for an active character skill.</summary>
public enum SkillEffectKind : byte
{
    /// <summary>Spatial arc/circle strike hitting monsters in range and orientation.</summary>
    ArcStrike = 0,

    /// <summary>Self-targeted health &amp; stamina restoration aura (plus DoT cleanse at higher tiers).</summary>
    SelfRestore = 1,

    /// <summary>Forward dash/leap strike along aim direction with landing AoE impact (ADR-048).</summary>
    DashStrike = 2,

    /// <summary>Fires a fan of piercing/elemental projectiles toward aim direction (ADR-048).</summary>
    ProjectileVolley = 3,

    /// <summary>Detonates an AoE spell zone around the aimed ground point (ADR-048).</summary>
    GroundNova = 4,

    /// <summary>Self-targeted restoration + timed defensive/attack/haste buff (ADR-048).</summary>
    SelfBuff = 5,

    /// <summary>Always-on passive weapon or tool mastery scaling automatically with equipped gear.</summary>
    PassiveMastery = 6,
}
