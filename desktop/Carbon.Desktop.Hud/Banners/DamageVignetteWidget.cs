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
/// or frostbitten, and a beating red one at low health (<see cref="LowHealthBeat"/>). Low health is never hidden: under
/// another edge the outermost <see cref="WarningBands"/> bands stay red. Drawn under every HUD widget.
/// </summary>
internal sealed class DamageVignetteWidget
{
    private const int Bands = 8;
    private const float BandThickness = 9f;

    /// <summary>The outer bands that stay red under another edge at low health.</summary>
    internal const int WarningBands = 2;

    private static readonly ColorRgba s_hit = new(200, 24, 24, 255);
    private static readonly ColorRgba s_poison = new(96, 190, 40, 255);
    private static readonly ColorRgba s_slow = new(120, 180, 240, 255);
    private static readonly ColorRgba s_blind = new(6, 6, 10, 255);

    private bool _lowHealth;

    /// <summary>Gets the edge tint and its peak alpha for this frame (alpha 0 = nothing to draw).</summary>
    internal static (ColorRgba Color, float Alpha) Resolve(
        IWorldCombatView world, float animTime, bool lowHealth = false, bool steady = false)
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

        return lowHealth ? (s_hit, LowHealthBeat.Alpha(animTime, steady)) : (default, 0f);
    }

    /// <summary>
    /// Gets the colour of band <paramref name="band"/>, counted from the screen's edge, under <paramref name="tint"/> while
    /// low health beats at <paramref name="warning"/> (0 for none).
    /// </summary>
    internal static ColorRgba BandColor(int band, (ColorRgba Color, float Alpha) tint, float warning)
    {
        (ColorRgba color, float alpha) = band < WarningBands && warning > 0f ? (s_hit, MathF.Max(warning, tint.Color == s_hit ? tint.Alpha : 0f)) : tint;
        byte faded = (byte)Math.Clamp(alpha * (1f - (band / (float)Bands)) * 0.45f, 0f, 255f);
        return color with { A = faded };
    }

    /// <summary>Advances the low-health state one frame and gets the edge to draw.</summary>
    internal (ColorRgba Color, float Alpha) Follow(IWorldCombatView world, float animTime, bool inMenu, bool steady)
    {
        _lowHealth = LowHealthWarning.IsActive(
            _lowHealth, world.LocalPlayerHealth, world.LocalPlayerMaxHealth, world.LocalDeath is not null, inMenu);
        return Resolve(world, animTime, _lowHealth, steady);
    }

    public void DrawGeometry(
        GeometryBatch batch, IWorldCombatView world, int viewportWidth, int viewportHeight, float animTime, bool inMenu, bool steady)
    {
        ArgumentNullException.ThrowIfNull(batch);
        (ColorRgba Color, float Alpha) tint = this.Follow(world, animTime, inMenu, steady);
        float warning = _lowHealth ? LowHealthBeat.Alpha(animTime, steady) : 0f;
        if (tint.Alpha <= 0.5f && warning <= 0f)
        {
            return;
        }

        for (int b = 0; b < Bands; b++)
        {
            // Strongest at the edge, fading inward.
            ColorRgba band = BandColor(b, tint, warning);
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
