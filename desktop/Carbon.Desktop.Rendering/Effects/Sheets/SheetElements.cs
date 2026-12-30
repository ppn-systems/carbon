// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Attacks;

namespace Carbon.Desktop.Rendering.Effects.Sheets;

/// <summary>
/// Which element a sheet of an attack shows. The phase packet names the sheet, so the zone, the burst and the casting
/// hands take their colours from it (ADR-164).
/// </summary>
internal static class SheetElements
{
    /// <summary>
    /// Gets the element of <paramref name="sheet"/>, or <see langword="null"/> for no sheet and for one that says none, as
    /// the plain impacts do.
    /// </summary>
    public static Element? Of(byte sheet) => (VfxClipId)sheet switch
    {
        VfxClipId.ExplosionFlameSmall or VfxClipId.ExplosionEpicLarge or VfxClipId.FireBurnSmall or VfxClipId.FireInfernoLarge
            or VfxClipId.InfernoCataclysm or VfxClipId.FireColumnPillar => Element.Fire,
        VfxClipId.IceSphereBurst => Element.Frost,
        VfxClipId.BubbleBurstLarge or VfxClipId.TidalFrostDome => Element.Water,
        VfxClipId.ExplosionShockLarge or VfxClipId.LightningBurstSmall or VfxClipId.LightningBurstLarge or VfxClipId.LightningStrikeLarge
            or VfxClipId.LightningAuraLarge or VfxClipId.TwoColorStorm or VfxClipId.SkyLightningBolt or VfxClipId.BlueLightningArc => Element.Storm,
        VfxClipId.SpellPoisonLarge or VfxClipId.SplatterAcidLarge or VfxClipId.AcidPool or VfxClipId.PoisonGasBurst
            or VfxClipId.PoisonGasRing => Element.Venom,
        VfxClipId.ExplosionVoidLarge or VfxClipId.SpellDeathLarge or VfxClipId.SkullSmokeLarge => Element.Dark,
        VfxClipId.ExplosionNovaLarge or VfxClipId.WarpDashLarge or VfxClipId.ChargeUpSmall => Element.Arcane,
        VfxClipId.SmokeSlamLarge or VfxClipId.ShockwaveCircle => Element.Earth,
        VfxClipId.LightBurstLarge or VfxClipId.SpellHealSmall or VfxClipId.SpellHealLarge => Element.Life,
        VfxClipId.None or VfxClipId.ImpactBlueSmall or VfxClipId.ImpactBlueLarge or VfxClipId.ImpactGoldLarge or VfxClipId.ImpactVioletLarge
            or VfxClipId.ImpactHeavyLarge or VfxClipId.ImpactWhiteSmall or VfxClipId.ImpactYellowLarge or VfxClipId.SparkleBurstSmall
            or VfxClipId.SpellDefenseLarge or VfxClipId.SpellAttackLarge or VfxClipId.SpellHasteLarge or VfxClipId.SymbolWarningSmall
            or VfxClipId.StunnedStars or _ => null,
    };
}
