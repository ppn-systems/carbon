// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Progression.Skills;

/// <summary>Client presentation animation &amp; VFX archetype decoupled from numeric skill IDs.</summary>
public enum SkillAnimationArchetype : byte
{
    /// <summary>360-degree spinning slash ring.</summary>
    SpinSlash = 0,

    /// <summary>Directional arcane cone wave.</summary>
    ArcaneWave = 1,

    /// <summary>Self healing/stamina burst aura.</summary>
    SelfAura = 2,

    /// <summary>Heavy leaping ground-shatter slam.</summary>
    EarthSlam = 3,

    /// <summary>High-speed spectral dash slash.</summary>
    ShadowDash = 4,

    /// <summary>Multi-arrow / venom fan volley.</summary>
    VolleyShot = 5,

    /// <summary>Targeted flame/meteor detonation.</summary>
    FlameBurst = 6,

    /// <summary>Sky-to-ground lightning strike.</summary>
    LightningStrike = 7,

    /// <summary>Protective shield / war-haste aura.</summary>
    GuardAegis = 8,

    /// <summary>Passive unarmed fist mastery glyph.</summary>
    UnarmedFist = 9,

    /// <summary>Passive sword mastery glyph.</summary>
    BladeEdge = 10,

    /// <summary>Passive magic staff mastery glyph.</summary>
    StaffFocus = 11,

    /// <summary>Passive bow mastery glyph.</summary>
    BowString = 12,

    /// <summary>Passive woodcutting axe mastery glyph.</summary>
    AxeCleaver = 13,

    /// <summary>Passive mining pickaxe mastery glyph.</summary>
    PickaxeStrike = 14,
}
