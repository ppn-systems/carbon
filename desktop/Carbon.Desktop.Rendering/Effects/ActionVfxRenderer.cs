// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// Renders action-specific combat and harvesting VFX ribbons (tapered melee slash arcs,
/// overhead woodcutter cleaves, and mining shockwave sparks) synchronized with vector rig swings.
/// </summary>
public static class ActionVfxRenderer
{
    /// <summary>Draws active player or entity swing trails in world space.</summary>
    public static void DrawActionTrail(
        GeometryBatch batch,
        Vector2 origin,
        ActionAnimationKind kind,
        Vector2 direction,
        float progress,
        byte comboStep,
        uint itemId = 0U)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (kind == ActionAnimationKind.None || progress >= 1f)
        {
            return;
        }

        Vector2 dir = direction.LengthSquared() > 1e-4f ? Vector2.Normalize(direction) : Vector2.UnitY;
        float baseAngle = MathF.Atan2(dir.Y, dir.X);
        float fade = 1f - MathF.Pow(progress, 1.8f);
        byte alpha = (byte)Math.Clamp(fade * 235f, 0f, 255f);

        switch (kind)
        {
            case ActionAnimationKind.SwordSlash:
                WeaponReleasePainter.DrawSwordCleaveRibbon(batch, origin + new Vector2(0f, -6f), baseAngle, progress, comboStep, alpha);
                break;

            case ActionAnimationKind.AxeChop:
                WeaponReleasePainter.DrawAxeTimberCleave(batch, origin + new Vector2(0f, -6f), dir, baseAngle, progress, alpha);
                break;

            case ActionAnimationKind.PickaxeMine:
                WeaponReleasePainter.DrawPickaxeImpactBurst(
                    batch,
                    origin + new Vector2(0f, -6f),
                    dir,
                    baseAngle,
                    progress,
                    alpha,
                    isCrystalPick: itemId == StarterGameCatalog.CrystalPickaxe);
                break;

            case ActionAnimationKind.MonsterStrike:
                MonsterAttackPainter.DrawMonsterStrikeArc(batch, origin + new Vector2(0f, -4f), baseAngle, progress, alpha);
                break;

            case ActionAnimationKind.SpinSlash:
                SpinSlashPainter.DrawWhirlwindNova(batch, origin + new Vector2(0f, -6f), progress, alpha);
                break;

            case ActionAnimationKind.ArcaneWave:
                ArcaneWavePainter.DrawArcaneNovaCone(batch, origin + new Vector2(0f, -6f), baseAngle, progress, alpha);
                break;

            case ActionAnimationKind.SelfAura:
                HealPainter.DrawVitalSurgeAura(batch, origin + new Vector2(0f, -8f), progress, alpha);
                break;

            case ActionAnimationKind.EarthSlam:
                MonsterAttackPainter.DrawMonsterHeavySlam(batch, origin, dir, progress, alpha);
                break;

            case ActionAnimationKind.ShadowDash:
                WeaponReleasePainter.DrawSwordCleaveRibbon(batch, origin + new Vector2(0f, -6f), baseAngle, progress, comboStep, alpha);
                break;

            case ActionAnimationKind.VolleyShot:
                WeaponReleasePainter.DrawBowReleaseStreak(batch, origin + new Vector2(0f, -6f), dir, progress, alpha);
                break;

            case ActionAnimationKind.FlameBurst:
                MonsterAttackPainter.DrawMonsterSpellCastBurst(batch, origin + new Vector2(0f, -8f), dir, progress, alpha);
                break;

            case ActionAnimationKind.LightningStrike:
                ArcaneWavePainter.DrawArcaneNovaCone(batch, origin + new Vector2(0f, -6f), baseAngle, progress, alpha);
                break;

            case ActionAnimationKind.GuardAegis:
                HealPainter.DrawVitalSurgeAura(batch, origin + new Vector2(0f, -8f), progress, alpha);
                break;

            case ActionAnimationKind.BowShot:
                WeaponReleasePainter.DrawBowReleaseStreak(batch, origin + new Vector2(0f, -6f), dir, progress, alpha);
                break;

            case ActionAnimationKind.StaffCast:
                WeaponReleasePainter.DrawStaffCastBurst(batch, origin + new Vector2(0f, -8f), dir, progress, alpha, isCrystal: itemId == StarterGameCatalog.CrystalStaff);
                break;

            case ActionAnimationKind.MonsterBowShot:
                WeaponReleasePainter.DrawBowReleaseStreak(batch, origin + new Vector2(0f, -6f), dir, progress, alpha);
                break;

            case ActionAnimationKind.MonsterSpellCast:
                MonsterAttackPainter.DrawMonsterSpellCastBurst(batch, origin + new Vector2(0f, -8f), dir, progress, alpha);
                break;

            case ActionAnimationKind.MonsterHeavySlam:
                MonsterAttackPainter.DrawMonsterHeavySlam(batch, origin, dir, progress, alpha);
                break;

            case ActionAnimationKind.None:
            case ActionAnimationKind.Punch:
            case ActionAnimationKind.ConsumeItem:
            case ActionAnimationKind.PlaceStructure:
            default:
                break;
        }
    }
}
