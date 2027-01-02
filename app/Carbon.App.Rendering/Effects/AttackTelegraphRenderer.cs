// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Effects.Sheets;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.Effects;

/// <summary>
/// Draws the danger zones of monster attacks on the ground from the server's <see cref="AttackPhaseView"/>: a dashed rim
/// where the blow reaches, a fill that grows toward it as the blow comes, a white rim in the last moments and a
/// white flash on the strike. When the fill meets the rim, the blow lands. Each way of striking has its shape and mark
/// (ADR-158): a swing's wedge, a slam's circle with cracks, a shot's line or fan, a marked spell's rune and caster line, a
/// cone, and a leap's landing shadow. Zero allocation.
/// </summary>
public static class AttackTelegraphRenderer
{
    /// <summary>How long before the strike the rim turns white and thick.</summary>
    public const float WarningSeconds = 0.15f;

    /// <summary>How long the flash of the strike lasts.</summary>
    public const float StrikeFlashSeconds = 0.09f;

    private const float DriftCellsPerSecond = 12f;
    private const float WindupFillShare = 0.75f; // the rest of the zone fills while the blow travels
    private const byte RimAlpha = 230;
    private const float FillStartAlpha = 40f;
    private const float FillEndAlpha = 90f;
    private const byte FillEdgeAlpha = 150;
    private const float FlashAlpha = 140f;
    private const byte MarkAlpha = 190;

    private static readonly ColorRgba s_meleeColor = new(250, 204, 21, 255);
    private static readonly ColorRgba s_shotColor = new(248, 113, 113, 255);
    private static readonly ColorRgba s_spellColor = new(192, 132, 252, 255);
    private static readonly ColorRgba s_leapColor = new(249, 115, 22, 255);
    private static readonly ColorRgba s_warning = new(255, 247, 214, 245);
    private static readonly ColorRgba s_landingShadow = new(10, 14, 23, 110);

    /// <summary>Draws the danger zone of <paramref name="attack"/>.</summary>
    /// <param name="batch">Geometry batch (world space).</param>
    /// <param name="attackerPos">Attacker foot position.</param>
    /// <param name="attack">Attack phase view; the only source of the timing.</param>
    /// <param name="animTime">Global animation time in seconds (for the drift of the dashes).</param>
    /// <param name="ink">One colour for the whole zone, for a picture in one ink. <see langword="null"/> takes the colour of the
    /// element of the attack's sheet (ADR-164), or without one the colour of the kind of attack.</param>
    /// <param name="feel">The player's flash and motion settings.</param>
    /// <param name="plain">A plain rim and fill (the Low preset).</param>
    public static void Draw(GeometryBatch batch, Vector2 attackerPos, in AttackPhaseView attack, float animTime, ColorRgba? ink = null, ImpactFeelOptions feel = default, bool plain = false)
    {
        ArgumentNullException.ThrowIfNull(batch);
        bool striking = attack.StrikeSeconds is >= 0f and < StrikeFlashSeconds;
        if (!striking && (!attack.IsActive || attack.Phase is AttackPhase.Active or AttackPhase.Recovery))
        {
            return;
        }

        float progress = Math.Clamp(attack.PhaseProgress, 0f, 1f);
        Vector2 direction = attack.Direction.LengthSquared() > 1e-4f ? Vector2.Normalize(attack.Direction) : Vector2.UnitX;
        float drift = feel.ReduceMotion || plain ? 0f : animTime * DriftCellsPerSecond;
        ColorRgba? own = ink ?? (SheetElements.Of(attack.VisualVfxId) is { } element ? ElementInks.Of(element).Middle : null);
        if (striking)
        {
            DrawFlash(batch, attackerPos, direction, in attack, feel);
            return;
        }

        switch (attack.AttackKind)
        {
            case AttackKind.Melee:
            case AttackKind.Spell:
                DrawBlow(batch, attackerPos, direction, in attack, progress, own, drift, plain);
                break;

            case AttackKind.Leap:
                DrawLeap(batch, attackerPos, in attack, progress, own ?? s_leapColor, drift, plain);
                break;

            case AttackKind.Projectile:
                DrawAim(batch, attackerPos, in attack, progress, own ?? s_shotColor, drift);
                break;

            default:
                break;
        }
    }

    // A swing, slam or spell fills its zone; a slam cracks the ground and a marked spell carries a rune.
    private static void DrawBlow(
        GeometryBatch batch,
        Vector2 attackerPos,
        Vector2 direction,
        in AttackPhaseView attack,
        float progress,
        ColorRgba? own,
        float drift,
        bool plain)
    {
        float fill = attack.Phase == AttackPhase.Windup ? WindupFillShare * progress : WindupFillShare + ((1f - WindupFillShare) * progress);
        ColorRgba color = own ?? (attack.AttackKind == AttackKind.Melee ? s_meleeColor : s_spellColor);
        DrawArea(batch, ZoneOf(attackerPos, direction, in attack), fill, color, drift, plain, Warns(in attack, progress));
        if (attack.IsSlam)
        {
            ColorRgba crack = color.WithAlpha(RimAlpha);
            TelegraphMarks.SlamCracks(batch, attackerPos, attack.AreaRadius, fill, TelegraphNib.Shade(crack));
            TelegraphMarks.SlamCracks(batch, attackerPos, attack.AreaRadius, fill, TelegraphNib.Ink(crack));
        }
        else if (attack.AttackKind == AttackKind.Spell && attack.Shape == AttackAreaShape.Circle)
        {
            DrawLine(batch, attackerPos, attack.Target, color.WithAlpha(MarkAlpha), drift);
            if (!plain)
            {
                ColorRgba rune = color.WithAlpha(RimAlpha);
                TelegraphMarks.Rune(batch, attack.Target, TelegraphNib.Shade(rune));
                TelegraphMarks.Rune(batch, attack.Target, TelegraphNib.Ink(rune));
            }
        }
    }

    // Where the blow reaches: the circle around a slam, the wedge before a swing or a cone, else the circle it lands on.
    private static TelegraphArea ZoneOf(Vector2 attackerPos, Vector2 direction, in AttackPhaseView attack)
    {
        if (attack.IsSlam)
        {
            return TelegraphArea.Circle(attackerPos, attack.AreaRadius);
        }

        return attack.AttackKind == AttackKind.Melee || (attack.AttackKind == AttackKind.Spell && attack.Shape == AttackAreaShape.Cone)
            ? TelegraphArea.Wedge(attackerPos, direction, attack.AreaRadius, attack.HalfAngleRadians)
            : TelegraphArea.Circle(attack.Target, attack.AreaRadius);
    }

    // The last moments before the hit. Only Travel ends in it: a wind-up cannot tell whether a flight still follows.
    private static bool Warns(in AttackPhaseView attack, float progress) =>
        attack.Phase == AttackPhase.Travel
        && attack.PhaseSeconds > 0f
        && (1f - progress) * attack.PhaseSeconds <= WarningSeconds;

    private static void DrawLeap(GeometryBatch batch, Vector2 attackerPos, in AttackPhaseView attack, float progress, ColorRgba color, float drift, bool plain)
    {
        // A leap strikes where it lands, after the flight: the fill and the shadow grow in flight, not in the crouch.
        float flight = attack.Phase == AttackPhase.Travel ? progress : 0f;
        float grow = 0.3f + (0.7f * flight);
        PixelGround.Disk(batch, attack.Target, attack.AreaRadius * grow, attack.AreaRadius * grow * PixelGround.Flatten, s_landingShadow);
        DrawLine(batch, attackerPos, attack.Target, color.WithAlpha(MarkAlpha), drift);
        DrawArea(batch, TelegraphArea.Circle(attack.Target, attack.AreaRadius), flight, color, drift, plain, Warns(in attack, progress));
    }

    private static void DrawFlash(GeometryBatch batch, Vector2 attackerPos, Vector2 direction, in AttackPhaseView attack, ImpactFeelOptions feel)
    {
        if (attack.AttackKind == AttackKind.Projectile)
        {
            return;
        }

        float left = 1f - (attack.StrikeSeconds.GetValueOrDefault() / StrikeFlashSeconds);
        float strength = feel.ReduceFlashes ? ImpactFeelOptions.ReducedFlashScale : 1f;
        TelegraphArea area = ZoneOf(attackerPos, direction, in attack);
        area.Fill(batch, PixelGround.Pixel(batch), area.Radius, ColorRgba.White.WithAlpha((byte)(FlashAlpha * left * strength)));
    }

    /// <summary>Draws a still dashed circle with a faint fill in <paramref name="color"/>: how far a blast would reach.</summary>
    public static void DrawReach(GeometryBatch batch, Vector2 centre, float radius, ColorRgba color, bool plain)
    {
        ArgumentNullException.ThrowIfNull(batch);
        TelegraphArea area = TelegraphArea.Circle(centre, radius);
        float px = PixelGround.Pixel(batch);
        area.Fill(batch, px, radius, color.WithAlpha((byte)FillStartAlpha));
        DrawRim(batch, in area, px, 1, TelegraphNib.Shade(color), !plain, 0f);
        DrawRim(batch, in area, px, 1, TelegraphNib.Ink(color), !plain, 0f);
    }

    /// <summary>A circle of danger that is no monster's blow, as a charge's: fill meeting rim is when it strikes.</summary>
    public static void DrawDanger(GeometryBatch batch, Vector2 centre, float radius, float fill, float drift, bool plain, bool warning) =>
        DrawArea(batch, TelegraphArea.Circle(centre, radius), fill, s_meleeColor, drift, plain, warning);

    // Fill meets rim is the hit.
    private static void DrawArea(GeometryBatch batch, in TelegraphArea area, float fill, ColorRgba color, float drift, bool plain, bool warning)
    {
        float px = PixelGround.Pixel(batch);
        if (fill > 0f)
        {
            float radius = area.Radius * fill;
            area.Fill(batch, px, radius, color.WithAlpha((byte)(FillStartAlpha + ((FillEndAlpha - FillStartAlpha) * fill))));
            if (!plain)
            {
                area.Curve(batch, px, radius, 2, TelegraphNib.Ink(color.WithAlpha(FillEdgeAlpha)), dashed: false, 0f);
            }
        }

        ColorRgba rim = warning ? s_warning : color.WithAlpha(RimAlpha);
        int thickness = warning ? 2 : 1;
        DrawRim(batch, in area, px, thickness, TelegraphNib.Shade(rim), !plain, drift);
        DrawRim(batch, in area, px, thickness, TelegraphNib.Ink(rim), !plain, drift);
    }

    private static void DrawRim(GeometryBatch batch, in TelegraphArea area, float px, int thickness, TelegraphNib nib, bool dashed, float drift)
    {
        area.Curve(batch, px, area.Radius, thickness, nib, dashed, drift);
        area.Sides(batch, px, thickness, nib, dashed, drift);
    }

    private static void DrawLine(GeometryBatch batch, Vector2 from, Vector2 to, ColorRgba color, float drift)
    {
        TelegraphMarks.Dashes(batch, from, to, TelegraphNib.Shade(color), drift);
        TelegraphMarks.Dashes(batch, from, to, TelegraphNib.Ink(color), drift);
    }

    private static void DrawAim(GeometryBatch batch, Vector2 attackerPos, in AttackPhaseView attack, float progress, ColorRgba color, float drift)
    {
        if (attack.Phase != AttackPhase.Windup)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        ColorRgba line = color.WithAlpha((byte)(90 + (110 * progress)));
        DrawLine(batch, attackerPos, attack.Target, line, drift);
        if (attack.IsVolley)
        {
            // The outer shots of the fan, as long as the middle one.
            Vector2 aim = attack.Target - attackerPos;
            DrawLine(batch, attackerPos, attackerPos + Rotate(aim, attack.HalfAngleRadians), line, drift);
            DrawLine(batch, attackerPos, attackerPos + Rotate(aim, -attack.HalfAngleRadians), line, drift);
        }

        // Four corner brackets close on the point aimed at, from 14 pixels out to 6.
        int reach = (int)MathF.Round(float.Lerp(14f, 6f, progress));
        ColorRgba ink = color.WithAlpha((byte)(150 + (90 * progress)));
        DrawBrackets(batch, px, attack.Target, reach, TelegraphNib.Shade(ink));
        DrawBrackets(batch, px, attack.Target, reach, TelegraphNib.Ink(ink));
    }

    private static void DrawBrackets(GeometryBatch batch, float px, Vector2 target, int reach, TelegraphNib nib)
    {
        int cx = (int)MathF.Round(target.X / px);
        int cy = (int)MathF.Round(target.Y / px);
        const int Arm = 4;
        for (int corner = 0; corner < 4; corner++)
        {
            int sx = (corner & 1) == 0 ? -1 : 1;
            int sy = (corner & 2) == 0 ? -1 : 1;
            int column = sx < 0 ? cx - reach : cx + reach - 1;
            int row = sy < 0 ? cy - reach : cy + reach - 1;
            nib.Block(batch, px, sx < 0 ? column : column - Arm + 1, row, Arm);
            nib.Block(batch, px, column, sy < 0 ? row + 1 : row - Arm + 1, 1, Arm - 1);
        }
    }

    private static Vector2 Rotate(Vector2 way, float radians)
    {
        (float sin, float cos) = MathF.SinCos(radians);
        return new Vector2((way.X * cos) - (way.Y * sin), (way.X * sin) + (way.Y * cos));
    }
}
