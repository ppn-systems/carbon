// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// Paints the effect of an action over its caster: one look per skill, the casts and strikes of monsters and what leaves a
/// bow or staff, all in pixels on the world grid. Held weapons trace their own swings (<see cref="WeaponTrailRenderer"/>).
/// </summary>
public static class ActionVfxRenderer
{
    /// <summary>Draws the effect of one action in world space.</summary>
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

        PixelSurface surface = new(batch);
        Paint(ref surface, origin, kind, direction, progress, comboStep, itemId == StarterGameCatalog.CrystalStaff);
    }

    /// <summary>Paints the effect of one action onto <paramref name="surface"/>.</summary>
    internal static void Paint(
        ref PixelSurface surface,
        Vector2 origin,
        ActionAnimationKind kind,
        Vector2 direction,
        float progress,
        byte comboStep,
        bool crystalStaff)
    {
        CastFrame frame = CastFrame.At(origin, direction, kind, progress);
        if (MoteColour(kind) is ColorRgba mote)
        {
            CastMotesPainter.Paint(ref surface, in frame, mote);
        }

        switch (kind)
        {
            case ActionAnimationKind.SwordSlash:
                WeaponReleasePainter.Slash(ref surface, in frame, progress, comboStep);
                break;

            case ActionAnimationKind.BowShot:
            case ActionAnimationKind.MonsterBowShot:
                WeaponReleasePainter.Bow(ref surface, in frame, progress);
                break;

            case ActionAnimationKind.StaffCast:
                WeaponReleasePainter.Staff(ref surface, in frame, progress, crystalStaff);
                break;

            case ActionAnimationKind.SpinSlash:
                SpinSlashPainter.Paint(ref surface, in frame);
                break;

            case ActionAnimationKind.FlameBurst:
                FlameBurstPainter.Paint(ref surface, in frame);
                break;

            case ActionAnimationKind.LightningStrike:
                LightningPainter.Paint(ref surface, in frame);
                break;

            case ActionAnimationKind.ArcaneWave:
                ArcaneWavePainter.Paint(ref surface, in frame);
                break;

            case ActionAnimationKind.EarthSlam:
                EarthSlamPainter.Paint(ref surface, in frame);
                break;

            case ActionAnimationKind.ShadowDash:
                ShadowDashPainter.Paint(ref surface, in frame);
                break;

            case ActionAnimationKind.VolleyShot:
                VolleyPainter.Paint(ref surface, in frame);
                break;

            case ActionAnimationKind.SelfAura:
                HealPainter.Paint(ref surface, in frame);
                break;

            case ActionAnimationKind.GuardAegis:
                AegisPainter.Paint(ref surface, in frame);
                break;

            case ActionAnimationKind.MonsterStrike:
                MonsterAttackPainter.Strike(ref surface, in frame, progress);
                break;

            case ActionAnimationKind.MonsterSpellCast:
                MonsterAttackPainter.SpellCast(ref surface, in frame, progress);
                break;

            case ActionAnimationKind.MonsterHeavySlam:
                MonsterAttackPainter.Slam(ref surface, in frame, progress);
                break;

            // Hero swings are traced along the held weapon; uses and building show none.
            case ActionAnimationKind.None:
            case ActionAnimationKind.AxeChop:
            case ActionAnimationKind.PickaxeMine:
            case ActionAnimationKind.Punch:
            case ActionAnimationKind.ConsumeItem:
            case ActionAnimationKind.PlaceStructure:
            default:
                break;
        }
    }

    // The colour of the motes that gather before a skill; other actions have none.
    private static ColorRgba? MoteColour(ActionAnimationKind kind) => kind switch
    {
        ActionAnimationKind.SpinSlash => new ColorRgba(250, 204, 21),
        ActionAnimationKind.FlameBurst => new ColorRgba(249, 115, 22),
        ActionAnimationKind.LightningStrike => new ColorRgba(196, 181, 253),
        ActionAnimationKind.ArcaneWave => new ColorRgba(168, 85, 247),
        ActionAnimationKind.EarthSlam => new ColorRgba(253, 186, 116),
        ActionAnimationKind.ShadowDash => new ColorRgba(167, 139, 250),
        ActionAnimationKind.VolleyShot => new ColorRgba(253, 224, 71),
        ActionAnimationKind.SelfAura => new ColorRgba(74, 222, 128),
        ActionAnimationKind.GuardAegis => new ColorRgba(254, 249, 195),
        ActionAnimationKind.None
            or ActionAnimationKind.SwordSlash
            or ActionAnimationKind.AxeChop
            or ActionAnimationKind.PickaxeMine
            or ActionAnimationKind.MonsterStrike
            or ActionAnimationKind.ConsumeItem
            or ActionAnimationKind.PlaceStructure
            or ActionAnimationKind.BowShot
            or ActionAnimationKind.StaffCast
            or ActionAnimationKind.MonsterBowShot
            or ActionAnimationKind.MonsterSpellCast
            or ActionAnimationKind.MonsterHeavySlam
            or ActionAnimationKind.Punch
            or _ => null,
    };
}
