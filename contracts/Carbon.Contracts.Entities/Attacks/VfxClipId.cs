// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Attacks;

/// <summary>
/// Stable byte identifiers mapping to curated 15 FPS spritesheet animations declared in <c>resources/vfx/vfx.json</c> (ADR-048).
/// </summary>
public enum VfxClipId : byte
{
    /// <summary>No spritesheet clip.</summary>
    None = 0,

    /// <summary>Small blue directional slash/impact.</summary>
    ImpactBlueSmall = 1,

    /// <summary>Large blue symmetrical ring slash/impact.</summary>
    ImpactBlueLarge = 2,

    /// <summary>Large gold symmetrical heavy slash/cleave.</summary>
    ImpactGoldLarge = 3,

    /// <summary>Large violet directional dash/strike slash.</summary>
    ImpactVioletLarge = 4,

    /// <summary>Large earthshatter symmetrical heavy impact.</summary>
    ImpactHeavyLarge = 5,

    /// <summary>Small white directional impact.</summary>
    ImpactWhiteSmall = 6,

    /// <summary>Large yellow directional piercing impact.</summary>
    ImpactYellowLarge = 7,

    /// <summary>Small stylized flame explosion.</summary>
    ExplosionFlameSmall = 8,

    /// <summary>Large epic orange explosion.</summary>
    ExplosionEpicLarge = 9,

    /// <summary>Large intense yellow supernova explosion.</summary>
    ExplosionNovaLarge = 10,

    /// <summary>Large violet arcane/void explosion.</summary>
    ExplosionVoidLarge = 11,

    /// <summary>Large orange shockwave explosion.</summary>
    ExplosionShockLarge = 12,

    /// <summary>Small looping flame plume.</summary>
    FireBurnSmall = 13,

    /// <summary>Large looping inferno flame plume.</summary>
    FireInfernoLarge = 14,

    /// <summary>Small violet lightning spark burst.</summary>
    LightningBurstSmall = 15,

    /// <summary>Large violet lightning discharge burst.</summary>
    LightningBurstLarge = 16,

    /// <summary>Large sky-to-ground lightning bolt strike.</summary>
    LightningStrikeLarge = 17,

    /// <summary>Large crackling blue lightning aura.</summary>
    LightningAuraLarge = 18,

    /// <summary>Large radiant expanding light burst.</summary>
    LightBurstLarge = 19,

    /// <summary>Large directional water/slime bubble burst.</summary>
    BubbleBurstLarge = 20,

    /// <summary>Small sparkle restoration burst.</summary>
    SparkleBurstSmall = 21,

    /// <summary>Small healing spell aura.</summary>
    SpellHealSmall = 22,

    /// <summary>Large healing spell aura.</summary>
    SpellHealLarge = 23,

    /// <summary>Large blue defense buff shield spell.</summary>
    SpellDefenseLarge = 24,

    /// <summary>Large red attack buff war-chant spell.</summary>
    SpellAttackLarge = 25,

    /// <summary>Large green haste buff spell.</summary>
    SpellHasteLarge = 26,

    /// <summary>Large green poison cloud spell.</summary>
    SpellPoisonLarge = 27,

    /// <summary>Large crimson necrotic/death spell.</summary>
    SpellDeathLarge = 28,

    /// <summary>Large spectral warp dash trail.</summary>
    WarpDashLarge = 29,

    /// <summary>Small focused energy charge-up ring.</summary>
    ChargeUpSmall = 30,

    /// <summary>Large symmetrical ground slam dust burst.</summary>
    SmokeSlamLarge = 31,

    /// <summary>Large stylized skull smoke burst.</summary>
    SkullSmokeLarge = 32,

    /// <summary>Large green acid/ooze splatter burst.</summary>
    SplatterAcidLarge = 33,

    /// <summary>Small boss phase warning exclamation symbol.</summary>
    SymbolWarningSmall = 34,

    /// <summary>Bubbling green acid/poison pool loop anchored flat on the ground.</summary>
    AcidPool = 35,

    /// <summary>Directional billowing green poison gas burst.</summary>
    PoisonGasBurst = 36,

    /// <summary>Symmetrical green toxic gas ring explosion.</summary>
    PoisonGasRing = 37,

    /// <summary>Frost/water azure energy sphere detonation.</summary>
    IceSphereBurst = 38,

    /// <summary>Ground-hugging tidal water / frost dome shockwave.</summary>
    TidalFrostDome = 39,

    /// <summary>Dual-tone azure lightning and golden shockwave detonation.</summary>
    TwoColorStorm = 40,

    /// <summary>Earth/impact golden circle shockwave blast.</summary>
    ShockwaveCircle = 41,

    /// <summary>Massive boss mushroom fire-and-smoke cataclysm detonation.</summary>
    InfernoCataclysm = 42,

    /// <summary>Upright erupting flame pillar anchored at ground level.</summary>
    FireColumnPillar = 43,

    /// <summary>Tall sky-to-ground ocean lightning bolt anchored at impact foot.</summary>
    SkyLightningBolt = 44,

    /// <summary>Compact upright azure lightning arc pillar.</summary>
    BlueLightningArc = 45,

    /// <summary>Orbiting yellow stun/confusion stars above head.</summary>
    StunnedStars = 46,
}
