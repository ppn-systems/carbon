// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Status.Vitals;

/// <summary>
/// The HP, MP, stamina, food and rest meters above the hotbar, on the grid of <see cref="VitalsLayout"/>. Depends strictly
/// on <see cref="IWorldCombatView"/>.
/// </summary>
internal sealed class VitalsClusterWidget
{
    /// <summary>Height of the vitals row.</summary>
    internal const float RowHeight = HudBarLayout.VitalsRowHeight;

    private static readonly ColorRgba s_hitFlash = new(255, 240, 232);
    private static readonly ColorRgba s_lowRim = new(255, 59, 48);
    private static readonly ColorRgba s_lowFill = new(255, 214, 206);

    /// <summary>The most the low-health beat lays over the fill, and the rim's alpha between and at the top of a beat.</summary>
    private const float FillGlow = 90f;
    private const float RimRest = 120f;

    private readonly NeedTilePainter _tiles = new();
    private float _shake;

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont captionFont, IWorldCombatView combat, float startX, float barsY)
    {
        VitalsLayout r = VitalsLayout.At(startX, barsY);
        _tiles.DrawSkin(spriteBatch, skin, captionFont, combat, in r);
    }

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldCombatView combat,
        CombatFeedbackTracker? feedback,
        float startX,
        float barsY,
        float lowHealth,
        bool reduceMotion,
        bool reduceFlashes)
    {
        VitalsLayout r = VitalsLayout.At(startX, barsY);

        // Displayed (eased) fills and ghost trails when the tracker is present; otherwise the true ratios.
        VitalsRatios raw = VitalsRatios.From(combat);
        VitalsDisplayState? display = feedback?.Vitals;

        float hp = display?.Hp ?? raw.Hp;
        float hitAge = display?.HitAge ?? float.MaxValue;
        _shake = reduceMotion ? 0f : MathF.Round(MeterSmoothing.HitShake(hitAge));
        RectangleF health = r.Hp;
        health = new RectangleF(health.X + _shake, health.Y, health.Width, health.Height);
        ColorRgba ghost = !reduceFlashes && hitAge < MeterSmoothing.HitFlashSeconds ? s_hitFlash : UiPalette.BorderActive;
        bool low = lowHealth > 0f;
        float rise = LowHealthBeat.Rise(lowHealth);
        ColorRgba rim = !low ? MeterPainter.Rim : s_lowRim with { A = (byte)(RimRest + ((255f - RimRest) * rise)) };
        MeterPainter.Draw(batch, in health, hp, display is null ? hp : Math.Max(display.HpGhost, hp), ghost, in MeterColors.Health, MeterPainter.NotchShare(combat.LocalPlayerMaxHealth), rim);
        if (low)
        {
            float fill = MathF.Round(health.Width * Math.Clamp(hp, 0f, 1f));
            batch.FillRectangle(new RectangleF(health.X, health.Y, fill, health.Height), s_lowFill with { A = (byte)(FillGlow * rise) });
            batch.DrawRectangle(new RectangleF(health.X - 2f, health.Y - 2f, health.Width + 4f, health.Height + 4f), rim, 1f);
        }

        float mp = display?.Mp ?? raw.Mp;
        RectangleF mana = r.Mp;
        MeterPainter.Draw(batch, in mana, mp, display?.MpGhost ?? mp, UiPalette.BorderActive, in MeterColors.Mana, MeterPainter.NotchShare(combat.LocalPlayerMaxMana), MeterPainter.Rim);

        float stamina = display?.Stamina ?? raw.Stamina;
        RectangleF staminaRect = r.Stamina;
        MeterColors staminaColors = combat.LocalPlayerStaminaExhausted ? MeterColors.Exhausted : MeterColors.Stamina;
        MeterPainter.Draw(batch, in staminaRect, stamina, display?.StaminaGhost ?? stamina, UiPalette.BorderActive, in staminaColors, MeterPainter.NotchShare(combat.LocalPlayerMaxStamina), MeterPainter.Rim);
        MeterPainter.DrawStaminaCues(batch, in staminaRect, combat.LocalPlayerStaminaExhausted, combat.LocalPlayerStaminaFlash);

        NeedTilePainter.DrawGeometry(batch, combat, display, in raw, in r);
        CosinessBadge.DrawGeometry(batch, combat.LocalPlayerCosinessLevel, r.CosinessBadge);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        BitmapFont captionFont,
        IWorldCombatView combat,
        float startX,
        float barsY)
    {
        VitalsLayout r = VitalsLayout.At(startX, barsY);
        const float valueScale = UiMetrics.BodyScale;
        ColorRgba black = UiPalette.TextOutline;
        RectangleF health = r.Hp;
        health = new RectangleF(health.X + _shake, health.Y, health.Width, health.Height);

        Span<char> hpBuffer = stackalloc char[24];
        ReadOnlySpan<char> hpText = FormatCompactRatio(hpBuffer, (int)MathF.Ceiling(combat.LocalPlayerHealth), (int)MathF.Ceiling(combat.LocalPlayerMaxHealth));
        UiText.DrawCenteredText(spriteBatch, font, hpText, health, UiPalette.TextPrimary, black, valueScale);

        Span<char> mpBuffer = stackalloc char[24];
        ReadOnlySpan<char> mpText = FormatCompactRatio(mpBuffer, (int)MathF.Floor(combat.LocalPlayerMana), (int)MathF.Ceiling(combat.LocalPlayerMaxMana));
        UiText.DrawCenteredText(spriteBatch, font, mpText, r.Mp, UiPalette.TextPrimary, black, valueScale);

        // The stamina bar is too thin for numbers; only the exhausted state is spelled out, centred on it.
        if (combat.LocalPlayerStaminaExhausted)
        {
            UiText.DrawCenteredText(spriteBatch, captionFont, GameText.Get("stamina.exhausted"), r.Stamina, UiPalette.TextPrimary, black, 1f);
        }

        _tiles.DrawText(spriteBatch, captionFont, combat, in r);
    }

    internal static ReadOnlySpan<char> FormatCompactRatio(Span<char> buffer, int current, int max)
    {
        NumberText numbers = GameText.Numbers;
        int pos = numbers.Compact((ulong)Math.Max(0, current), buffer);
        if (pos < buffer.Length)
        {
            buffer[pos++] = '/';
        }

        pos += numbers.Compact((ulong)Math.Max(0, max), buffer[pos..]);
        return buffer[..pos];
    }
}
