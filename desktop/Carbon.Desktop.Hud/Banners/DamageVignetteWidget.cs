// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Combat.Statuses.Config;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Hud.Banners;

/// <summary>
/// Screen-edge feedback (ADR-029 D10): a red vignette that fades after the local player takes damage, a pulsing green
/// edge while poisoned, a dark edge while blind (darker at a smaller view, ADR-036 D9), a cold blue edge while slowed
/// or frostbitten, and, when nothing else claims the edge, a beating red one at low health. Drawn under every HUD widget.
/// </summary>
internal sealed class DamageVignetteWidget
{
    private const int Bands = 8;
    private const float BandThickness = 9f;

    private static readonly ColorRgba s_hit = new(200, 24, 24, 255);
    private static readonly ColorRgba s_poison = new(96, 190, 40, 255);
    private static readonly ColorRgba s_slow = new(120, 180, 240, 255);
    private static readonly ColorRgba s_blind = new(6, 6, 10, 255);

    private const float BeatRestAlpha = 40f;
    private const float BeatPeakAlpha = 140f;
    private const float SteadyAlpha = 45f;

    private bool _lowHealth;

    /// <summary>Gets the edge tint and its peak alpha for this frame (alpha 0 = nothing to draw).</summary>
    internal static (ColorRgba Color, float Alpha) Resolve(
        IWorldCombatView world, float animTime, bool lowHealth = false, bool reduceFlashes = false)
    {
        ArgumentNullException.ThrowIfNull(world);
        float hit = Math.Clamp(world.LocalDamageVignetteTimer / IWorldCombatView.HitVignetteFadeSeconds, 0f, 1f);
        if (hit > 0f)
        {
            return (s_hit, 150f * hit);
        }

        (bool poisoned, bool slowed, float view) = ActiveFlags(world.StatusEffectDefinitions, world.LocalStatusEffects);
        if (view < 1f)
        {
            // The server already shrank the view (AoI); the dark edge tells the player why monsters vanished.
            return (s_blind, 255f * Math.Clamp(1f - view, 0f, 1f) * 1.6f);
        }

        if (poisoned)
        {
            return (s_poison, 55f + (25f * MathF.Sin(animTime * 3f)));
        }

        if (slowed)
        {
            return (s_slow, 50f);
        }

        return lowHealth ? (s_hit, BeatAlpha(world, animTime, reduceFlashes)) : (default, 0f);
    }

    /// <summary>Advances the low-health state one frame and gets the edge to draw.</summary>
    internal (ColorRgba Color, float Alpha) Follow(IWorldCombatView world, float animTime, bool inMenu, bool reduceFlashes)
    {
        _lowHealth = LowHealthWarning.IsActive(
            _lowHealth, world.LocalPlayerHealth, world.LocalPlayerMaxHealth, world.Death.View is not null, inMenu);
        return Resolve(world, animTime, _lowHealth, reduceFlashes);
    }

    public void DrawGeometry(
        GeometryBatch batch, IWorldCombatView world, int viewportWidth, int viewportHeight, float animTime, bool inMenu, bool reduceFlashes)
    {
        ArgumentNullException.ThrowIfNull(batch);
        (ColorRgba color, float alpha) = this.Follow(world, animTime, inMenu, reduceFlashes);
        if (alpha <= 0.5f)
        {
            return;
        }

        for (int b = 0; b < Bands; b++)
        {
            // Strongest at the edge, fading inward.
            byte a = (byte)Math.Clamp(alpha * (1f - (b / (float)Bands)) * 0.45f, 0f, 255f);
            ColorRgba band = new(color.R, color.G, color.B, a);
            float inset = b * BandThickness;
            float w = viewportWidth - (inset * 2f);
            float h = viewportHeight - (inset * 2f);
            if (w <= 0f || h <= 0f)
            {
                break;
            }

            batch.FillRectangle(new RectangleF(inset, inset, w, BandThickness), band);
            batch.FillRectangle(new RectangleF(inset, inset + h - BandThickness, w, BandThickness), band);
            batch.FillRectangle(new RectangleF(inset, inset + BandThickness, BandThickness, h - (BandThickness * 2f)), band);
            batch.FillRectangle(new RectangleF(inset + w - BandThickness, inset + BandThickness, BandThickness, h - (BandThickness * 2f)), band);
        }
    }

    // One beat at the top of each period, or a steady faint edge for players who turned flashes down.
    private static float BeatAlpha(IWorldCombatView world, float animTime, bool reduceFlashes)
    {
        if (reduceFlashes)
        {
            return SteadyAlpha;
        }

        float period = LowHealthWarning.PeriodSeconds(world.LocalPlayerHealth / world.LocalPlayerMaxHealth);
        float beat = 0.5f + (0.5f * MathF.Cos(MathF.Tau * animTime / period));
        return BeatRestAlpha + ((BeatPeakAlpha - BeatRestAlpha) * beat);
    }

    private static (bool Poisoned, bool Slowed, float View) ActiveFlags(StatusEffectCatalog catalog, IReadOnlyList<LocalStatusEffect> effects)
    {
        bool poisoned = false;
        bool slowed = false;
        float view = 1f;
        for (int i = 0; i < effects.Count; i++)
        {
            if (!catalog.TryGet(effects[i].EffectId, out StatusEffectDefinition def))
            {
                continue;
            }

            // Frostbite is a non-lethal damage effect too, but it chills (slower stamina): it gets the cold edge.
            bool chills = def.StaminaRegenMultiplier < 1f;
            poisoned |= def.Root || (def.Magnitude > 0f && !def.Lethal && !chills);
            slowed |= def.MoveSpeedMultiplier < 1f || chills;
            if (def.ViewRadiusMultiplier < 1f && effects[i].Magnitude is > 0f and < 1f)
            {
                view = MathF.Min(view, effects[i].Magnitude);
            }
        }

        return (poisoned, slowed, view);
    }
}
