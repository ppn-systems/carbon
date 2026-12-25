// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Abstractions.World.Combat;

/// <summary>
/// Semantic visual action kind used by the client renderer to select sprite clips and VFX trails.
/// </summary>
public enum ActionAnimationKind : byte
{
    /// <summary>No active action.</summary>
    None = 0,

    /// <summary>Mele weapon cleave/slash.</summary>
    SwordSlash = 1,

    /// <summary>Woodcutting axe chop against flora.</summary>
    AxeChop = 2,

    /// <summary>Mining pickaxe strike against ore or stone.</summary>
    PickaxeMine = 3,

    /// <summary>Enemy strike lunge.</summary>
    MonsterStrike = 4,

    /// <summary>Eating a meal.</summary>
    ConsumeItem = 5,

    /// <summary>Hammering: building, repairing or upgrading (ADR-135).</summary>
    Hammer = 6,

    /// <summary>360-degree spinning Whirlwind / melee burst cleave.</summary>
    SpinSlash = 7,

    /// <summary>Directional crystal Arcane Wave / shockwave.</summary>
    ArcaneWave = 8,

    /// <summary>Self-targeted restoration / empowerment aura.</summary>
    SelfAura = 9,

    /// <summary>Ranged physical bow release shot.</summary>
    BowShot = 10,

    /// <summary>Arcane staff projectile spell cast.</summary>
    StaffCast = 11,

    /// <summary>Monster ranged bow draw and arrow release.</summary>
    MonsterBowShot = 12,

    /// <summary>Monster arcane/hex spell cast.</summary>
    MonsterSpellCast = 13,

    /// <summary>Monster heavy two-handed slam / ground smash.</summary>
    MonsterHeavySlam = 14,

    /// <summary>Bare-hand punch (no weapon or tool held): jab and hook alternate.</summary>
    Punch = 15,

    /// <summary>Heavy leaping Earthshatter slam (ADR-048).</summary>
    EarthSlam = 16,

    /// <summary>High-speed spectral dash cleave (ADR-048).</summary>
    ShadowDash = 17,

    /// <summary>Multi-arrow / poison fan volley (ADR-048).</summary>
    VolleyShot = 18,

    /// <summary>Targeted explosive flame burst (ADR-048).</summary>
    FlameBurst = 19,

    /// <summary>Sky-to-ground thunderstrike cast (ADR-048).</summary>
    LightningStrike = 20,

    /// <summary>Protective iron shield / war-haste aura (ADR-048).</summary>
    GuardAegis = 21,

    /// <summary>Drinking a dose (ADR-135).</summary>
    Drink = 22,

    /// <summary>Reaching for a door, a chest or a station.</summary>
    Reach = 23,

    /// <summary>Taking a structure down.</summary>
    Fell = 24,

    /// <summary>Making a plot with the hoe.</summary>
    Till = 25,

    /// <summary>Sowing a seed or planting a sapling.</summary>
    Sow = 26,

    /// <summary>Pouring water on a plot.</summary>
    Pour = 27,

    /// <summary>Reaping or picking up.</summary>
    Pluck = 28,

    /// <summary>Digging for a treasure.</summary>
    Dig = 29,

    /// <summary>Kneeling to pray.</summary>
    Kneel = 30,
}
