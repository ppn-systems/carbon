// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Economy.Enchanting;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Enchanting;

namespace Carbon.Desktop.Hud.Crafting.Enchanting;

/// <summary>
/// What moves on the enchant tab: the rune circle while the server weaves, the burst and the lit line when its answer
/// arrives, and the shake of a refusal. Reduce Motion keeps only the fading light; Reduce Flashes dims it.
/// </summary>
internal sealed class EnchantingEffects
{
    private const float ResultSeconds = 1.6f;
    private const float PendingTimeout = 5f;
    private const float ShakeSeconds = 0.45f;
    private const float LightSeconds = 0.4f;
    private const float LightAlpha = 90f;
    private const float FlashShare = 0.35f;
    private const float RuneRadius = 86f;

    private static readonly ColorRgba s_light = new(176, 104, 226, 255);

    private float _pending;
    private float _result;
    private float _shake;
    private float _time;
    private EnchantOutcomeView _answer;

    /// <summary>Gets a value indicating whether a request is waiting for the server.</summary>
    public bool IsPending => _pending > 0f;

    /// <summary>Gets a value indicating whether an answer is still being shown.</summary>
    public bool IsShowingResult => _result > 0f;

    public void Update(float dt)
    {
        _time += dt;
        _pending = MathF.Max(0f, _pending - dt);
        _result = MathF.Max(0f, _result - dt);
        _shake = MathF.Max(0f, _shake - dt);
    }

    public void BeginPending() => _pending = PendingTimeout;

    public void EndPending() => _pending = 0f;

    public void Play(EnchantOutcomeView answer)
    {
        _answer = answer;
        _result = ResultSeconds;
        _shake = answer.Succeeded ? 0f : ShakeSeconds;
    }

    /// <summary>Drops the answer: it belonged to another item.</summary>
    public void Clear()
    {
        _result = 0f;
        _shake = 0f;
    }

    /// <summary>Gets how far the button is pushed aside by a refusal.</summary>
    public float Shake(bool reduceMotion) =>
        _shake > 0f && !reduceMotion ? MathF.Round(MathF.Sin(_shake * 70f) * 3f * (_shake / ShakeSeconds)) : 0f;

    /// <summary>Gets the light on line <paramref name="index"/>: violet and fading after it changed, else clear.</summary>
    public ColorRgba LineLight(int index, bool reduceFlashes)
    {
        float age = ResultSeconds - _result;
        if (_result <= 0f || age >= LightSeconds || !_answer.Succeeded || _answer.Action == EnchantAction.Cleanse || _answer.LineIndex != index)
        {
            return default;
        }

        float alpha = LightAlpha * (reduceFlashes ? FlashShare : 1f) * (1f - UiMotion.EaseInCubic(age / LightSeconds));
        return new ColorRgba(s_light.R, s_light.G, s_light.B, (byte)MathF.Round(alpha));
    }

    /// <summary>Draws the rune circle around the item and, after an answer, what flies out of it.</summary>
    public void DrawGeometry(GeometryBatch batch, Vector2 center, in EnchantGlow glow, GraphicsQuality quality, bool reduceMotion)
    {
        this.DrawRuneCircle(batch, center, quality, reduceMotion);
        if (_result <= 0f || reduceMotion)
        {
            return;
        }

        float k = _result / ResultSeconds;
        if (_answer.Succeeded)
        {
            ColorRgba aura = glow.Lines > 0 ? EnchantAuraStyles.GetColour(glow.Kind, _time) : EnchantGlint.Violet;
            EnchantAura.DrawBurst(batch, center, aura, 3f, 100f, 1f - k);
            return;
        }

        float radius = 26f + ((1f - k) * 70f);
        for (int i = 0; i < 10; i++)
        {
            float angle = (i * MathF.Tau / 10f) + 0.3f;
            Vector2 at = center + new Vector2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius * 0.85f);
            batch.FillRectangle(new RectangleF(MathF.Floor(at.X), MathF.Floor(at.Y), 2f, 2f), UiPalette.DangerText.WithAlphaFactor(k));
        }
    }

    // Eight rune blocks orbit the item: slowly at rest, fast while the server weaves.
    private void DrawRuneCircle(GeometryBatch batch, Vector2 center, GraphicsQuality quality, bool reduceMotion)
    {
        bool weaving = this.IsPending;
        float time = reduceMotion || quality == GraphicsQuality.Low ? 0f : _time;
        float radius = weaving ? RuneRadius - 4f + (3f * MathF.Sin(time * 9f)) : RuneRadius;
        int runes = quality == GraphicsQuality.Low ? 4 : 8;
        const float Px = 4f;
        for (int i = 0; i < runes; i++)
        {
            float angle = (time * (weaving ? 4.2f : 0.6f)) + (i * MathF.Tau / runes);
            float x = MathF.Floor(center.X + (MathF.Cos(angle) * radius) - (Px * 0.5f));
            float y = MathF.Floor(center.Y + (MathF.Sin(angle) * radius * 0.9f) - (Px * 0.5f));
            ColorRgba color = (i % 2) == 0 ? EnchantGlint.Violet : EnchantGlint.Deep;
            batch.FillRectangle(new RectangleF(x, y, Px, Px), color.WithAlphaFactor(weaving ? 1f : 0.65f));
            if (quality == GraphicsQuality.High && (i % 2) == 0)
            {
                batch.FillRectangle(new RectangleF(x + Px, y, 1f, Px), EnchantGlint.Core.WithAlphaFactor(0.5f));
            }
        }
    }
}
