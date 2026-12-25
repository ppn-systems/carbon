// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// Draws the danger zones of monster attacks on the ground from the server's <see cref="AttackPhaseView"/>: a dashed rim
/// where the blow reaches, a fill that grows toward it as the blow comes, a white rim in the last moments and a
/// white flash on the strike. When the fill meets the rim, the blow lands. Zero allocation.
/// </summary>
public static class AttackTelegraphRenderer
{
    /// <summary>How long before the strike the rim turns white and thick.</summary>
    public const float WarningSeconds = 0.15f;

    /// <summary>How long the flash of the strike lasts.</summary>
    public const float StrikeFlashSeconds = 0.09f;

    private const float DashCells = 6f;
    private const float GapCells = 3f;
    private const float DriftCellsPerSecond = 12f;
    private const float WindupFillShare = 0.75f; // the rest of the zone fills while the blow travels
    private const byte RimAlpha = 230;
    private const float FillStartAlpha = 40f;
    private const float FillEndAlpha = 90f;
    private const byte FillEdgeAlpha = 150;
    private const float FlashAlpha = 140f;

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
    /// <param name="effectTint">Colour of the status effect the attack may apply (ADR-036 D10), replacing the attack kind's
    /// colour; <see langword="null"/> keeps it.</param>
    /// <param name="feel">The player's flash and motion settings.</param>
    /// <param name="plain">A plain rim and fill (the Low preset).</param>
    public static void Draw(GeometryBatch batch, Vector2 attackerPos, in AttackPhaseView attack, float animTime, ColorRgba? effectTint = null, ImpactFeelOptions feel = default, bool plain = false)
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
        if (striking)
        {
            DrawFlash(batch, attackerPos, direction, in attack, feel);
            return;
        }

        switch (attack.AttackKind)
        {
            case AttackKind.Melee:
            case AttackKind.Spell:
                float fill = attack.Phase == AttackPhase.Windup ? WindupFillShare * progress : WindupFillShare + ((1f - WindupFillShare) * progress);
                ColorRgba color = effectTint ?? (attack.AttackKind == AttackKind.Melee ? s_meleeColor : s_spellColor);
                DrawArea(batch, ZoneOf(attackerPos, direction, in attack), fill, color, drift, plain, Warns(in attack, progress));
                break;

            case AttackKind.Leap:
                DrawLeap(batch, attackerPos, in attack, progress, effectTint ?? s_leapColor, drift, plain);
                break;

            case AttackKind.Projectile:
                DrawAim(batch, attackerPos, in attack, progress, effectTint ?? s_shotColor, drift);
                break;

            default:
                break;
        }
    }

    // Where the blow reaches: the wedge before a swing or a cone, else the circle it lands on.
    private static Area ZoneOf(Vector2 attackerPos, Vector2 direction, in AttackPhaseView attack) =>
        attack.AttackKind == AttackKind.Melee || (attack.AttackKind == AttackKind.Spell && attack.Shape == AttackAreaShape.Cone)
            ? Area.Wedge(attackerPos, direction, attack.AreaRadius, attack.HalfAngleRadians)
            : Area.Circle(attack.Target, attack.AreaRadius);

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
        Dashes(batch, attackerPos, attack.Target, color.WithAlpha(100), drift);
        DrawArea(batch, Area.Circle(attack.Target, attack.AreaRadius), flight, color, drift, plain, Warns(in attack, progress));
    }

    private static void DrawFlash(GeometryBatch batch, Vector2 attackerPos, Vector2 direction, in AttackPhaseView attack, ImpactFeelOptions feel)
    {
        if (attack.AttackKind == AttackKind.Projectile)
        {
            return;
        }

        float left = 1f - (attack.StrikeSeconds.GetValueOrDefault() / StrikeFlashSeconds);
        float strength = feel.ReduceFlashes ? ImpactFeelOptions.ReducedFlashScale : 1f;
        Area area = ZoneOf(attackerPos, direction, in attack);
        area.Fill(batch, PixelGround.Pixel(batch), area.Radius, ColorRgba.White.WithAlpha((byte)(FlashAlpha * left * strength)));
    }

    // Fill meets rim is the hit.
    private static void DrawArea(GeometryBatch batch, in Area area, float fill, ColorRgba color, float drift, bool plain, bool warning)
    {
        float px = PixelGround.Pixel(batch);
        if (fill > 0f)
        {
            float radius = area.Radius * fill;
            area.Fill(batch, px, radius, color.WithAlpha((byte)(FillStartAlpha + ((FillEndAlpha - FillStartAlpha) * fill))));
            if (!plain)
            {
                area.Curve(batch, px, radius, 2, color.WithAlpha(FillEdgeAlpha), dashed: false, 0f);
            }
        }

        ColorRgba rim = warning ? s_warning : color.WithAlpha(RimAlpha);
        int thickness = warning ? 2 : 1;
        area.Curve(batch, px, area.Radius, thickness, rim, dashed: !plain, drift);
        area.Sides(batch, px, thickness, rim, !plain, drift);
    }

    private static void DrawAim(GeometryBatch batch, Vector2 attackerPos, in AttackPhaseView attack, float progress, ColorRgba color, float drift)
    {
        if (attack.Phase != AttackPhase.Windup)
        {
            return;
        }

        float px = PixelGround.Pixel(batch);
        Dashes(batch, attackerPos, attack.Target, color.WithAlpha((byte)(60 + (90 * progress))), drift);

        // Four corner brackets close on the point aimed at, from 14 pixels out to 6.
        int reach = (int)MathF.Round(float.Lerp(14f, 6f, progress));
        ColorRgba ink = color.WithAlpha((byte)(150 + (90 * progress)));
        int cx = (int)MathF.Round(attack.Target.X / px);
        int cy = (int)MathF.Round(attack.Target.Y / px);
        const int Arm = 4;
        for (int corner = 0; corner < 4; corner++)
        {
            int sx = (corner & 1) == 0 ? -1 : 1;
            int sy = (corner & 2) == 0 ? -1 : 1;
            int column = sx < 0 ? cx - reach : cx + reach - 1;
            int row = sy < 0 ? cy - reach : cy + reach - 1;
            PixelGround.Block(batch, px, sx < 0 ? column : column - Arm + 1, row, Arm, 1, ink);
            PixelGround.Block(batch, px, column, sy < 0 ? row + 1 : row - Arm + 1, 1, Arm - 1, ink);
        }
    }

    // A dashed line of art pixels, its dashes drifting toward the far end.
    private static void Dashes(GeometryBatch batch, Vector2 from, Vector2 to, ColorRgba color, float drift)
    {
        float px = PixelGround.Pixel(batch);
        Vector2 delta = to - from;
        float length = delta.Length();
        int steps = (int)(length / px);
        for (int i = 0; i < steps; i++)
        {
            if (Dash(i - drift))
            {
                Vector2 at = from + (delta * (i * px / length));
                PixelGround.Block(batch, px, (int)MathF.Round(at.X / px), (int)MathF.Round(at.Y / px), 1, 1, color);
            }
        }
    }

    private static bool Dash(float cells)
    {
        float place = cells % (DashCells + GapCells);
        return (place < 0f ? place + DashCells + GapCells : place) < DashCells;
    }

    // A circle, or the part of one a cone covers: the two shapes a blow can reach (the server tests circles, not ellipses).
    private readonly record struct Area(Vector2 Centre, float Radius, float From, float Sweep)
    {
        private bool IsCircle => this.Sweep >= MathF.Tau;

        public static Area Circle(Vector2 centre, float radius) => new(centre, radius, 0f, MathF.Tau);

        public static Area Wedge(Vector2 origin, Vector2 direction, float radius, float halfAngle)
        {
            float half = Math.Clamp(halfAngle, 0.05f, MathF.PI);
            return new Area(origin, radius, MathF.Atan2(direction.Y, direction.X) - half, half * 2f);
        }

        /// <summary>Fills the area out to <paramref name="radius"/>, one run of pixels a row (two past a half turn).</summary>
        public void Fill(GeometryBatch batch, float px, float radius, ColorRgba color)
        {
            int first = (int)MathF.Floor((this.Centre.Y - radius) / px);
            int last = (int)MathF.Ceiling((this.Centre.Y + radius) / px);
            for (int row = first; row < last; row++)
            {
                float y = ((row + 0.5f) * px) - this.Centre.Y;
                float square = (radius * radius) - (y * y);
                if (square <= 0f)
                {
                    continue;
                }

                float half = MathF.Sqrt(square);
                if (this.IsCircle)
                {
                    this.Run(batch, px, row, -half, half, color);
                }
                else if (this.Sweep <= MathF.PI)
                {
                    (float low, float high) = Between(this.From, this.From + this.Sweep, y, -half, half);
                    this.Run(batch, px, row, low, high, color);
                }
                else
                {
                    // Wider than a half turn: the circle without the narrow wedge left out.
                    (float low, float high) = Between(this.From + this.Sweep, this.From + MathF.Tau, y, -half, half);
                    if (high <= low)
                    {
                        this.Run(batch, px, row, -half, half, color);
                    }
                    else
                    {
                        this.Run(batch, px, row, -half, low, color);
                        this.Run(batch, px, row, high, half, color);
                    }
                }
            }
        }

        /// <summary>The curved edge at <paramref name="radius"/>, <paramref name="thickness"/> pixels in from it.</summary>
        public void Curve(GeometryBatch batch, float px, float radius, int thickness, ColorRgba color, bool dashed, float drift)
        {
            for (int ring = 0; ring < thickness; ring++)
            {
                float r = radius - ((ring + 0.5f) * px);
                if (r <= px)
                {
                    return;
                }

                int steps = (int)MathF.Ceiling(this.Sweep * r / px);
                (int X, int Y) previous = (int.MinValue, int.MinValue);
                for (int i = 0; i < steps; i++)
                {
                    float angle = this.From + (this.Sweep * ((i + 0.5f) / steps));
                    (float sin, float cos) = MathF.SinCos(angle);
                    (int X, int Y) cell = ((int)MathF.Floor((this.Centre.X + (cos * r)) / px), (int)MathF.Floor((this.Centre.Y + (sin * r)) / px));
                    if (cell != previous && (!dashed || Dash((angle * radius / px) - drift)))
                    {
                        PixelGround.Block(batch, px, cell.X, cell.Y, 1, 1, color);
                    }

                    previous = cell;
                }
            }
        }

        /// <summary>The two straight sides of a cone.</summary>
        public void Sides(GeometryBatch batch, float px, int thickness, ColorRgba color, bool dashed, float drift)
        {
            if (this.IsCircle)
            {
                return;
            }

            int steps = (int)(this.Radius / px);
            for (int side = 0; side < 2; side++)
            {
                (float sin, float cos) = MathF.SinCos(this.From + (side * this.Sweep));
                Vector2 along = new(cos, sin);
                Vector2 inward = side == 0 ? new Vector2(-sin, cos) : new Vector2(sin, -cos);
                for (int i = 1; i < steps; i++)
                {
                    if (dashed && !Dash(i - drift))
                    {
                        continue;
                    }

                    for (int t = 0; t < thickness; t++)
                    {
                        Vector2 at = this.Centre + (along * (i * px)) + (inward * ((t + 0.5f) * px));
                        PixelGround.Block(batch, px, (int)MathF.Floor(at.X / px), (int)MathF.Floor(at.Y / px), 1, 1, color);
                    }
                }
            }
        }

        // The part of [low, high] on a row that lies between two rays less than a half turn apart.
        private static (float Low, float High) Between(float from, float to, float y, float low, float high)
        {
            (float sinFrom, float cosFrom) = MathF.SinCos(from);
            (float sinTo, float cosTo) = MathF.SinCos(to);
            (low, high) = Clip(-sinFrom, cosFrom * y, low, high);
            return Clip(sinTo, -cosTo * y, low, high);
        }

        // Keeps the x with normal * x + rest >= 0.
        private static (float Low, float High) Clip(float normal, float rest, float low, float high)
        {
            if (normal > 1e-5f)
            {
                return (MathF.Max(low, -rest / normal), high);
            }

            if (normal < -1e-5f)
            {
                return (low, MathF.Min(high, -rest / normal));
            }

            return rest >= 0f ? (low, high) : (0f, 0f);
        }

        private void Run(GeometryBatch batch, float px, int row, float low, float high, ColorRgba color)
        {
            int from = (int)MathF.Round((this.Centre.X + low) / px);
            int to = (int)MathF.Round((this.Centre.X + high) / px);
            if (to > from)
            {
                PixelGround.Block(batch, px, from, row, to - from, 1, color);
            }
        }
    }
}
