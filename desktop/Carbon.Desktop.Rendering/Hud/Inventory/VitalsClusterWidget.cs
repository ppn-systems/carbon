// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.UiSkin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Survival.Components;

namespace Carbon.Desktop.Rendering.Hud.Inventory;

/// <summary>
/// Consolidated level badge, HP/MP/Stamina/Hunger/Rest meters, and XP strip rendered above the hotbar (SRP / ISP).
/// Depends strictly on <see cref="IWorldCombatView"/>.
/// </summary>
internal sealed class VitalsClusterWidget
{
    private const int VitalsBarCount = 5; // HP, MP, stamina, hunger, rest

    private readonly CachedText _levelLabel = new();
    private readonly CachedText _restLabel = new();
    private readonly CachedText _hungerLabel = new();

    public static void DrawGeometry(
        GeometryBatch batch,
        IWorldCombatView world,
        CombatFeedbackTracker? feedback,
        float startX,
        float totalWidth,
        float barsY,
        float xpY)
    {
        const float lvW = 62f;
        const float segGap = 5f;
        float barW = (totalWidth - lvW - (VitalsBarCount * segGap)) / VitalsBarCount;
        const float barH = 20f;

        // Level badge
        RectangleF lvRect = new(startX, barsY, lvW, barH);
        batch.FillRectangle(lvRect, CarbonUiPalette.WindowFill);
        batch.DrawRectangle(lvRect, world.LocalUnspentStatPoints > 0 ? CarbonUiPalette.BorderActive : CarbonUiPalette.BorderOuter, 1.2f);

        // HP bar
        float hpX = startX + lvW + segGap;
        float maxHp = MathF.Max(1f, world.LocalPlayerMaxHealth);
        float hpRatio = Math.Clamp(world.LocalPlayerHealth / maxHp, 0f, 1f);
        float ghostRatio = feedback is not null ? Math.Clamp(feedback.LocalGhostHpRatio, hpRatio, 1f) : hpRatio;
        DrawMeterGeometry(batch, new RectangleF(hpX, barsY, barW, barH), hpRatio, ghostRatio, CarbonUiPalette.HpFill);

        // MP bar
        float mpX = hpX + barW + segGap;
        float mpRatio = Math.Clamp(world.LocalPlayerMana / MathF.Max(1f, world.LocalPlayerMaxMana), 0f, 1f);
        DrawMeterGeometry(batch, new RectangleF(mpX, barsY, barW, barH), mpRatio, mpRatio, CarbonUiPalette.MpFill);

        // Stamina bar
        float staX = mpX + barW + segGap;
        float staRatio = Math.Clamp(world.LocalPlayerStamina / MathF.Max(1f, world.LocalPlayerMaxStamina), 0f, 1f);
        RectangleF staRect = new(staX, barsY, barW, barH);
        DrawMeterGeometry(batch, staRect, staRatio, staRatio, world.LocalPlayerStaminaExhausted ? CarbonUiPalette.StaminaExhaustedFill : CarbonUiPalette.StaminaFill);
        DrawStaminaCues(batch, in staRect, world.LocalPlayerStaminaExhausted, world.LocalPlayerStaminaFlash);

        // Hunger bar (food meter) with a thin meal-progress strip while eating
        float foodX = staX + barW + segGap;
        float foodRatio = Math.Clamp(world.LocalPlayerFood / MathF.Max(1f, world.LocalPlayerMaxFood), 0f, 1f);
        HungerState hungerState = (HungerState)world.LocalPlayerHungerState;
        ColorRgba foodFill = world.LocalPlayerFoodPoisoned ? CarbonUiPalette.PoisonFill
            : hungerState >= HungerState.Starving ? CarbonUiPalette.HpFill
            : hungerState >= HungerState.Hungry ? CarbonUiPalette.HungerWarnFill
            : CarbonUiPalette.HungerFill;
        DrawMeterGeometry(batch, new RectangleF(foodX, barsY, barW, barH), foodRatio, foodRatio, foodFill);
        float eatProgress = world.LocalPlayerEatProgress;
        if (eatProgress >= 0f)
        {
            batch.FillRectangle(
                new RectangleF(foodX, barsY + barH - 3f, barW * Math.Clamp(eatProgress, 0f, 1f), 3f),
                new ColorRgba(255, 255, 255, 200));
        }

        // Rest bar (ADR-018); a soft top highlight while sleeping or sitting
        float restX = foodX + barW + segGap;
        float restRatio = Math.Clamp(world.LocalPlayerRest / MathF.Max(1f, world.LocalPlayerMaxRest), 0f, 1f);
        ColorRgba restFill = (RestState)world.LocalPlayerRestState >= RestState.VeryTired ? CarbonUiPalette.RestWarnFill : CarbonUiPalette.RestFill;
        DrawMeterGeometry(batch, new RectangleF(restX, barsY, barW, barH), restRatio, restRatio, restFill);
        if (world.LocalPlayerRestMode != RestMode.None)
        {
            batch.FillRectangle(new RectangleF(restX, barsY, barW, 3f), new ColorRgba(200, 220, 255, 170));
        }

        // Thin XP bar across the hotbar width
        float xpRatio = Math.Clamp(world.LocalPlayerExperience / MathF.Max(1f, world.LocalPlayerXpToNext), 0f, 1f);
        RectangleF xpTrack = new(startX, xpY, totalWidth, 5f);
        batch.FillRectangle(xpTrack, CarbonUiPalette.SlotFill);
        if (xpRatio > 0.004f)
        {
            batch.FillRectangle(new RectangleF(startX, xpY, totalWidth * xpRatio, 5f), CarbonUiPalette.XpFill);
        }

        batch.DrawRectangle(xpTrack, CarbonUiPalette.BorderSubtle, 1f);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        BitmapFont font,
        IWorldCombatView world,
        float startX,
        float totalWidth,
        float barsY)
    {
        const float lvW = 62f;
        const float segGap = 5f;
        float barW = (totalWidth - lvW - (VitalsBarCount * segGap)) / VitalsBarCount;
        const float barH = 20f;
        const float textScale = 0.88f;
        ColorRgba black = CarbonUiPalette.TextOutline;

        string lvText = _levelLabel.Format(
            world.LocalUnspentStatPoints > 0 ? "hud.level_unspent" : "hud.level",
            new TextArg("level", world.LocalPlayerLevel));
        CarbonUiSkin.DrawCenteredText(
            spriteBatch,
            font,
            lvText,
            new RectangleF(startX, barsY, lvW, barH),
            world.LocalUnspentStatPoints > 0 ? CarbonUiPalette.TextWarm : CarbonUiPalette.TextPrimary,
            black,
            textScale);

        float hpX = startX + lvW + segGap;
        Span<char> hpBuffer = stackalloc char[24];
        ReadOnlySpan<char> hpText = FormatCompactRatio(hpBuffer, (int)MathF.Ceiling(world.LocalPlayerHealth), (int)MathF.Ceiling(world.LocalPlayerMaxHealth));
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, hpText, new RectangleF(hpX, barsY, barW, barH), CarbonUiPalette.TextPrimary, black, textScale);

        float mpX = hpX + barW + segGap;
        Span<char> mpBuffer = stackalloc char[24];
        ReadOnlySpan<char> mpText = FormatCompactRatio(mpBuffer, (int)MathF.Floor(world.LocalPlayerMana), (int)MathF.Ceiling(world.LocalPlayerMaxMana));
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, mpText, new RectangleF(mpX, barsY, barW, barH), CarbonUiPalette.TextPrimary, black, textScale);

        float staX = mpX + barW + segGap;
        Span<char> staBuffer = stackalloc char[24];
        ReadOnlySpan<char> staText = world.LocalPlayerStaminaExhausted
            ? GameText.Get("stamina.exhausted")
            : FormatCompactRatio(staBuffer, (int)MathF.Floor(world.LocalPlayerStamina), (int)MathF.Ceiling(world.LocalPlayerMaxStamina));
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, staText, new RectangleF(staX, barsY, barW, barH), CarbonUiPalette.TextPrimary, black, textScale);

        float foodX = staX + barW + segGap;
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, this.BuildHungerLabel(world), new RectangleF(foodX, barsY, barW, barH), CarbonUiPalette.TextPrimary, black, textScale);

        float restX = foodX + barW + segGap;
        CarbonUiSkin.DrawCenteredText(spriteBatch, font, this.BuildRestLabel(world), new RectangleF(restX, barsY, barW, barH), CarbonUiPalette.TextPrimary, black, textScale);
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

    /// <summary>
    /// ADR-033 cues on the stamina bar: a slow breathing pulse while exhausted, and a red flash that fades after a refused
    /// action.
    /// </summary>
    private static void DrawStaminaCues(GeometryBatch batch, in RectangleF rect, bool exhausted, float flash)
    {
        if (exhausted)
        {
            double seconds = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            float breath = 0.5f + (0.5f * MathF.Sin((float)(seconds * Math.Tau / 1.6)));
            batch.FillRectangle(rect, new ColorRgba(0, 0, 0, (byte)(40f + (70f * breath))));
        }

        if (flash > 0f)
        {
            ColorRgba red = CarbonUiPalette.StaminaRefusedFlash;
            byte alpha = (byte)(200f * Math.Clamp(flash, 0f, 1f));
            batch.FillRectangle(rect, new ColorRgba(red.R, red.G, red.B, alpha));
            batch.DrawRectangle(rect, new ColorRgba(255, 230, 220, alpha), 2f);
        }
    }

    private static void DrawMeterGeometry(
        GeometryBatch batch,
        in RectangleF rect,
        float ratio,
        float ghostRatio,
        ColorRgba fillColor)
    {
        batch.FillRectangle(new RectangleF(rect.X - 1f, rect.Y - 1f, rect.Width + 2f, rect.Height + 2f), new ColorRgba(8, 10, 14, 245));
        batch.FillRectangle(rect, CarbonUiPalette.SlotFill);
        if (ghostRatio > ratio + 0.004f)
        {
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, rect.Width * ghostRatio, rect.Height), CarbonUiPalette.BorderActive);
        }

        float fillW = rect.Width * ratio;
        if (fillW > 0.5f)
        {
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, fillW, rect.Height), fillColor);
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, fillW, 3f), new ColorRgba(255, 255, 255, 50));
        }

        batch.DrawRectangle(rect, CarbonUiPalette.BorderSubtle, 1f);
    }

    private string BuildRestLabel(IWorldCombatView world)
    {
        int pct = (int)MathF.Round(100f * Math.Clamp(world.LocalPlayerRest / MathF.Max(1f, world.LocalPlayerMaxRest), 0f, 1f));
        string key = world.LocalPlayerRestMode switch
        {
            RestMode.Sitting => "hud.rest.sitting",
            RestMode.Sleeping => "hud.rest.sleeping",
            RestMode.SleepingComfortable => "hud.rest.sleeping_comfortable",
            RestMode.None => (RestState)world.LocalPlayerRestState switch
            {
                RestState.Exhausted => "hud.rest.exhausted",
                RestState.VeryTired => "hud.rest.very_tired",
                RestState.Tired => "hud.rest.tired",
                RestState.Rested => "hud.rest.normal",
                _ => "hud.rest.normal",
            },
            _ => "hud.rest.normal",
        };
        return _restLabel.Format(key, new TextArg("pct", pct));
    }

    private string BuildHungerLabel(IWorldCombatView world)
    {
        if (world.LocalPlayerEatProgress >= 0f)
        {
            return GameText.Get("hud.food.eating");
        }

        int pct = (int)MathF.Round(100f * Math.Clamp(world.LocalPlayerFood / MathF.Max(1f, world.LocalPlayerMaxFood), 0f, 1f));
        string key = (HungerState)world.LocalPlayerHungerState switch
        {
            HungerState.Hungry => "hud.food.hungry",
            HungerState.UrgentlyHungry => "hud.food.ravenous",
            HungerState.Starving => "hud.food.starving",
            HungerState.Fed => world.LocalPlayerFoodPoisoned ? "hud.food.sick" : "hud.food.normal",
            _ => world.LocalPlayerFoodPoisoned ? "hud.food.sick" : "hud.food.normal",
        };
        return _hungerLabel.Format(key, new TextArg("pct", pct));
    }
}
