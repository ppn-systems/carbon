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
        uint itemId = 0U,
        float impactDistance = 0f,
        bool reduceMotion = false,
        bool reduceFlashes = false)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (kind == ActionAnimationKind.None || progress >= 1f)
        {
            return;
        }

        PixelSurface surface = new(batch);
        Paint(ref surface, origin, kind, direction, progress, comboStep, itemId == StarterGameCatalog.CrystalStaff, impactDistance, reduceMotion);
        PaintFlash(ref surface, origin, kind, direction, progress, reduceFlashes);
    }

    /// <summary>Draws the part of an effect that lies behind its caster; call it before the figure is drawn.</summary>
    public static void DrawBehind(GeometryBatch batch, Vector2 origin, ActionAnimationKind kind, float progress)
    {
        ArgumentNullException.ThrowIfNull(batch);
        PixelSurface surface = new(batch);
        PaintBehind(ref surface, origin, kind, progress);
    }

    /// <summary>Paints the part of an effect that lies behind its caster: the far half of the aegis.</summary>
    internal static void PaintBehind(ref PixelSurface surface, Vector2 origin, ActionAnimationKind kind, float progress)
    {
        if (kind != ActionAnimationKind.GuardAegis || progress >= 1f)
        {
            return;
        }

        CastFrame frame = CastFrame.At(origin, Vector2.UnitY, kind, progress, reduceMotion: false);
        AegisPainter.Paint(ref surface, in frame, behind: true);
    }

    /// <summary>Paints the effect of one action onto <paramref name="surface"/>.</summary>
    internal static void Paint(
        ref PixelSurface surface,
        Vector2 origin,
        ActionAnimationKind kind,
        Vector2 direction,
        float progress,
        byte comboStep,
        bool crystalStaff,
        float impactDistance = 0f,
        bool reduceMotion = false)
    {
        // The aegis keeps its own time: its far half is painted with the figure, which knows nothing of the setting.
        CastFrame frame = CastFrame.At(origin, direction, kind, progress, reduceMotion && kind != ActionAnimationKind.GuardAegis, impactDistance);
        if (MoteColour(kind) is ColorRgba mote)
        {
            CastMotesPainter.Paint(ref surface, in frame, mote);
        }

        switch (kind)
        {
            case ActionAnimationKind.SwordSlash:
                WeaponReleasePainter.Slash(ref surface, in frame, comboStep);
                break;

            case ActionAnimationKind.BowShot:
            case ActionAnimationKind.MonsterBowShot:
                WeaponReleasePainter.Bow(ref surface, in frame);
                break;

            case ActionAnimationKind.StaffCast:
                WeaponReleasePainter.Staff(ref surface, in frame, crystalStaff);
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
                MonsterAttackPainter.Strike(ref surface, in frame);
                break;

            case ActionAnimationKind.MonsterSpellCast:
                MonsterAttackPainter.SpellCast(ref surface, in frame);
                break;

            case ActionAnimationKind.MonsterHeavySlam:
                MonsterAttackPainter.Slam(ref surface, in frame);
                break;

            // Hero swings are traced along the held weapon; uses and building show none.
            case ActionAnimationKind.None:
            case ActionAnimationKind.AxeChop:
            case ActionAnimationKind.PickaxeMine:
            case ActionAnimationKind.Punch:
            case ActionAnimationKind.ConsumeItem:
            case ActionAnimationKind.Hammer:
            case ActionAnimationKind.Drink:
            case ActionAnimationKind.Reach:
            case ActionAnimationKind.Fell:
            case ActionAnimationKind.Till:
            case ActionAnimationKind.Sow:
            case ActionAnimationKind.Pour:
            case ActionAnimationKind.Pluck:
            case ActionAnimationKind.Dig:
            case ActionAnimationKind.Kneel:
            default:
                break;
        }
    }

    // The flash of a skill at the hand, over whatever the skill itself paints; it keeps the cast's own time, so reduced
    // motion does not hold it.
    private static void PaintFlash(ref PixelSurface surface, Vector2 origin, ActionAnimationKind kind, Vector2 aim, float progress, bool reduceFlashes)
    {
        if (MoteColour(kind) is ColorRgba colour && new CastFlash(progress * ActionDurations.Seconds(kind)).IsShown)
        {
            CastFlashPainter.Paint(ref surface, CastFlash.Hand(origin, aim), colour, reduceFlashes);
        }
    }

    /// <summary>Gets the colour of a skill's cast (its motes, flash and light); other actions have none.</summary>
    internal static ColorRgba? MoteColour(ActionAnimationKind kind) => kind switch
    {
        ActionAnimationKind.SpinSlash => SpinSlashPainter.Mote,
        ActionAnimationKind.FlameBurst => FlameBurstPainter.Mote,
        ActionAnimationKind.LightningStrike => LightningPainter.Mote,
        ActionAnimationKind.ArcaneWave => ArcaneWavePainter.Mote,
        ActionAnimationKind.EarthSlam => EarthSlamPainter.Mote,
        ActionAnimationKind.ShadowDash => ShadowDashPainter.Mote,
        ActionAnimationKind.VolleyShot => VolleyPainter.Mote,
        ActionAnimationKind.SelfAura => HealPainter.Mote,
        ActionAnimationKind.GuardAegis => AegisPainter.Mote,
        ActionAnimationKind.None
            or ActionAnimationKind.SwordSlash
            or ActionAnimationKind.AxeChop
            or ActionAnimationKind.PickaxeMine
            or ActionAnimationKind.MonsterStrike
            or ActionAnimationKind.ConsumeItem
            or ActionAnimationKind.Hammer
            or ActionAnimationKind.Drink
            or ActionAnimationKind.Reach
            or ActionAnimationKind.Fell
            or ActionAnimationKind.Till
            or ActionAnimationKind.Sow
            or ActionAnimationKind.Pour
            or ActionAnimationKind.Pluck
            or ActionAnimationKind.Dig
            or ActionAnimationKind.Kneel
            or ActionAnimationKind.BowShot
            or ActionAnimationKind.StaffCast
            or ActionAnimationKind.MonsterBowShot
            or ActionAnimationKind.MonsterSpellCast
            or ActionAnimationKind.MonsterHeavySlam
            or ActionAnimationKind.Punch
            or _ => null,
    };
}
