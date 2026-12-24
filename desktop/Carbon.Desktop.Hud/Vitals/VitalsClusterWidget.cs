// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Vitals;

/// <summary>
/// Consolidated level badge, HP/MP/Stamina/Hunger/Rest meters, and XP strip rendered above the hotbar (SRP / ISP).
/// Depends strictly on <see cref="IWorldCombatView"/>.
/// </summary>
internal sealed class VitalsClusterWidget
{
    private readonly NeedTilePainter _tiles = new();

    /// <summary>Height of the vitals row (HP/MP over stamina, food, rest).</summary>
    internal const float RowHeight = 30f;


    public static void DrawGeometry(
        GeometryBatch batch,
        IWorldCombatView world,
        CombatFeedbackTracker? feedback,
        float startX,
        float totalWidth,
        float barsY)
    {
        VitalsLayout r = VitalsLayout.Compute(startX, totalWidth, barsY);

        // Displayed (eased) fills and ghost trails when the tracker is present; otherwise the true ratios.
        VitalsRatios raw = VitalsRatios.From(world);
        VitalsDisplayState? display = feedback?.Vitals;

        float hpRatio = display?.Hp ?? raw.Hp;
        float ghostRatio = display is not null ? Math.Clamp(display.HpGhost, hpRatio, 1f) : hpRatio;
        MeterPainter.Draw(batch, in r.Hp, hpRatio, ghostRatio, UiPalette.HpFill);

        float mpRatio = display?.Mp ?? raw.Mp;
        float mpGhost = display?.MpGhost ?? mpRatio;
        MeterPainter.Draw(batch, in r.Mp, mpRatio, mpGhost, UiPalette.MpFill);

        // Stamina: a thin bar under HP and MP.
        float staRatio = display?.Stamina ?? raw.Stamina;
        float staGhost = display?.StaminaGhost ?? staRatio;
        MeterPainter.Draw(batch, in r.Stamina, staRatio, staGhost, world.LocalPlayerStaminaExhausted ? UiPalette.StaminaExhaustedFill : UiPalette.StaminaFill);
        MeterPainter.DrawStaminaCues(batch, in r.Stamina, world.LocalPlayerStaminaExhausted, world.LocalPlayerStaminaFlash);
        CosinessBadge.DrawGeometry(batch, world.LocalPlayerCosinessLevel, in r.Rest);

        NeedTilePainter.DrawGeometry(batch, world, display, in raw, in r);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        BitmapFont captionFont,
        IWorldCombatView world,
        float startX,
        float totalWidth,
        float barsY)
    {
        VitalsLayout r = VitalsLayout.Compute(startX, totalWidth, barsY);
        const float valueScale = UiMetrics.BodyScale;
        ColorRgba black = UiPalette.TextOutline;

        Span<char> hpBuffer = stackalloc char[24];
        ReadOnlySpan<char> hpText = FormatCompactRatio(hpBuffer, (int)MathF.Ceiling(world.LocalPlayerHealth), (int)MathF.Ceiling(world.LocalPlayerMaxHealth));
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, hpText, r.Hp, UiPalette.TextPrimary, black, valueScale);

        Span<char> mpBuffer = stackalloc char[24];
        ReadOnlySpan<char> mpText = FormatCompactRatio(mpBuffer, (int)MathF.Floor(world.LocalPlayerMana), (int)MathF.Ceiling(world.LocalPlayerMaxMana));
        NineSliceUiSkin.DrawCenteredText(spriteBatch, font, mpText, r.Mp, UiPalette.TextPrimary, black, valueScale);

        // The stamina bar is too thin for numbers; only the exhausted state is spelled out, centred on it.
        if (world.LocalPlayerStaminaExhausted)
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, captionFont, GameText.Get("stamina.exhausted"), r.Stamina, UiPalette.TextPrimary, black, 1f);
        }

        CosinessBadge.DrawText(spriteBatch, captionFont, world.LocalPlayerCosinessLevel, in r.Rest);

        _tiles.DrawText(spriteBatch, captionFont, world, in r);
    }

    internal static ReadOnlySpan<char> FormatCompactRatio(Span<char> buffer, int current, int max)
    {
        int pos = WriteCompactNumber(buffer, current);
        if (pos < buffer.Length)
        {
            buffer[pos++] = '/';
        }

        pos += WriteCompactNumber(buffer[pos..], max);
        return buffer[..pos];
    }

    private static int WriteCompactNumber(Span<char> buffer, int value)
    {
        if (value < 1000)
        {
            return value.TryFormat(buffer, out int len, provider: System.Globalization.CultureInfo.InvariantCulture) ? len : 0;
        }

        int tenths = (int)MathF.Round(value / 100f);
        int whole = tenths / 10;
        int frac = tenths % 10;
        if (!whole.TryFormat(buffer, out int pos, provider: System.Globalization.CultureInfo.InvariantCulture))
        {
            return 0;
        }

        if (frac > 0 && pos + 1 < buffer.Length)
        {
            buffer[pos++] = '.';
            buffer[pos++] = (char)('0' + frac);
        }

        if (pos < buffer.Length)
        {
            buffer[pos++] = 'K';
        }

        return pos;
    }
}
