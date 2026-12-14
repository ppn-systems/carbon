// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Survival.Components;

namespace Carbon.Desktop.Hud.Vitals;

/// <summary>
/// Consolidated level badge, HP/MP/Stamina/Hunger/Rest meters, and XP strip rendered above the hotbar (SRP / ISP).
/// Depends strictly on <see cref="IWorldCombatView"/>.
/// </summary>
internal sealed class VitalsClusterWidget
{
    private readonly CachedText _levelLabel = new();
    private readonly CachedText _restLabel = new();
    private readonly CachedText _hungerLabel = new();

    /// <summary>Height of the vitals row (badge, HP/MP over stamina, food, rest) above the XP strip.</summary>
    internal const float RowHeight = 30f;

    /// <summary>Height of the XP strip.</summary>
    internal const float ProgressStripHeight = 6f;

    private const float BadgeWidth = 50f;
    private const float MainBarHeight = 17f;
    private const float ThinBarHeight = 7f;
    private const float ThinBarGap = 3f;
    private const float SideBarHeight = 17f;

    public static void DrawGeometry(
        GeometryBatch batch,
        IWorldCombatView world,
        CombatFeedbackTracker? feedback,
        float startX,
        float totalWidth,
        float barsY,
        float xpY)
    {
        VitalsRects r = VitalsRects.Compute(startX, totalWidth, barsY);

        // Displayed (eased) fills and ghost trails when the tracker is present; otherwise the true ratios.
        VitalsRatios raw = VitalsRatios.From(world);
        VitalsDisplayState? display = feedback?.Vitals;

        DrawLevelBadge(batch, in r.Badge, world.LocalPlayerPotential >= 100UL);

        float hpRatio = display?.Hp ?? raw.Hp;
        float ghostRatio = display is not null ? Math.Clamp(display.HpGhost, hpRatio, 1f) : hpRatio;
        DrawMeterGeometry(batch, in r.Hp, hpRatio, ghostRatio, UiPalette.HpFill);

        float mpRatio = display?.Mp ?? raw.Mp;
        float mpGhost = display?.MpGhost ?? mpRatio;
        DrawMeterGeometry(batch, in r.Mp, mpRatio, mpGhost, UiPalette.MpFill);

        // Stamina: a thin bar under HP and MP.
        float staRatio = display?.Stamina ?? raw.Stamina;
        float staGhost = display?.StaminaGhost ?? staRatio;
        DrawMeterGeometry(batch, in r.Stamina, staRatio, staGhost, world.LocalPlayerStaminaExhausted ? UiPalette.StaminaExhaustedFill : UiPalette.StaminaFill);
        DrawStaminaCues(batch, in r.Stamina, world.LocalPlayerStaminaExhausted, world.LocalPlayerStaminaFlash);

        if (world.IsLocalPlayerCreative)
        {
            RectangleF creativeBadge = new(r.Food.X, r.Food.Y, r.Rest.Right - r.Food.X, r.Food.Height);
            batch.FillRectangle(new RectangleF(creativeBadge.X - 1f, creativeBadge.Y - 1f, creativeBadge.Width + 2f, creativeBadge.Height + 2f), UiPalette.BarRim);
            batch.FillRectangle(in creativeBadge, new ColorRgba(44, 34, 14, 235));
            batch.DrawRectangle(in creativeBadge, UiPalette.BorderActive, 1f);
        }
        else
        {
            // Hunger (food) gauge with a thin meal-progress strip while eating
            float foodRatio = display?.Food ?? raw.Food;
            HungerState hungerState = (HungerState)world.LocalPlayerHungerState;
            ColorRgba foodFill = world.LocalPlayerFoodPoisoned ? UiPalette.PoisonFill
                : hungerState >= HungerState.Starving ? UiPalette.HpFill
                : hungerState >= HungerState.Hungry ? UiPalette.HungerWarnFill
                : UiPalette.HungerFill;
            DrawMeterGeometry(batch, in r.Food, foodRatio, foodRatio, foodFill);
            float eatProgress = world.LocalPlayerEatProgress;
            if (eatProgress >= 0f)
            {
                batch.FillRectangle(
                    new RectangleF(r.Food.X, r.Food.Bottom - 3f, r.Food.Width * Math.Clamp(eatProgress, 0f, 1f), 3f),
                    UiPalette.ProgressOverlay);
            }

            // Rest gauge (ADR-018); a soft top highlight while sleeping or sitting
            float restRatio = display?.Rest ?? raw.Rest;
            ColorRgba restFill = (RestState)world.LocalPlayerRestState >= RestState.VeryTired ? UiPalette.RestWarnFill : UiPalette.RestFill;
            DrawMeterGeometry(batch, in r.Rest, restRatio, restRatio, restFill);
            if (world.LocalPlayerRestMode != RestMode.None)
            {
                batch.FillRectangle(new RectangleF(r.Rest.X, r.Rest.Y, r.Rest.Width, 3f), UiPalette.RestModeGlow);
            }
        }

        DrawXpBar(batch, startX, totalWidth, xpY, world.LocalPlayerPotential > 0UL ? 1f : 0f);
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
        VitalsRects r = VitalsRects.Compute(startX, totalWidth, barsY);
        const float valueScale = UiMetrics.BodyScale;
        ColorRgba black = UiPalette.TextOutline;

        bool hasTn = world.LocalPlayerPotential >= 100UL;
        string smText = _levelLabel.Format(
            hasTn ? "hud.power_badge_ready" : "hud.power_badge",
            new TextArg("power", Carbon.Desktop.Abstractions.Formatting.PowerNumberFormatter.FormatCompact(world.LocalPlayerPower)));
        NineSliceUiSkin.DrawCenteredText(spriteBatch, captionFont, smText, r.Badge, hasTn ? UiPalette.TextWarm : UiPalette.TextPrimary, black, 1f);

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

        if (world.IsLocalPlayerCreative)
        {
            RectangleF creativeBadge = new(r.Food.X, r.Food.Y, r.Rest.Right - r.Food.X, r.Food.Height);
            string badgeText = GameText.Get(world.IsLocalPlayerCreativeFlying ? "hud.creative_flying_badge" : "hud.creative_badge");
            NineSliceUiSkin.DrawCenteredText(spriteBatch, captionFont, badgeText, creativeBadge, UiPalette.TextWarm, black, 1f);
        }
        else
        {
            NineSliceUiSkin.DrawCenteredText(spriteBatch, captionFont, this.BuildHungerLabel(world), r.Food, UiPalette.TextPrimary, black, 1f);
            NineSliceUiSkin.DrawCenteredText(spriteBatch, captionFont, this.BuildRestLabel(world), r.Rest, UiPalette.TextPrimary, black, 1f);
        }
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
            ColorRgba red = UiPalette.StaminaRefusedFlash;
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
        batch.FillRectangle(new RectangleF(rect.X - 1f, rect.Y - 1f, rect.Width + 2f, rect.Height + 2f), UiPalette.BarRim);
        batch.FillRectangle(rect, UiPalette.BarTrack);
        if (ghostRatio > ratio + 0.004f)
        {
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, rect.Width * ghostRatio, rect.Height), UiPalette.BorderActive);
        }

        float fillW = rect.Width * ratio;
        if (fillW > 0.5f)
        {
            float shade = MathF.Max(1f, MathF.Floor(rect.Height * 0.3f));
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, fillW, rect.Height), fillColor);
            batch.FillRectangle(new RectangleF(rect.X, rect.Y, fillW, shade), UiPalette.BarHighlight);
            batch.FillRectangle(new RectangleF(rect.X, rect.Bottom - shade, fillW, shade), UiPalette.BarShade);
        }

        batch.DrawRectangle(rect, UiPalette.BorderSubtle, 1f);
    }

    /// <summary>The level as a rounded badge: brass ring while stat points wait to be spent.</summary>
    private static void DrawLevelBadge(GeometryBatch batch, in RectangleF badge, bool unspent)
    {
        float radius = badge.Height * 0.5f;
        ColorRgba ring = unspent ? UiPalette.BorderActive : UiPalette.BorderOuter;
        Vector2 left = new(badge.X + radius, badge.Y + radius);
        Vector2 right = new(badge.Right - radius, badge.Y + radius);
        batch.FillCircle(left, radius + 1.5f, ring, 20);
        batch.FillCircle(right, radius + 1.5f, ring, 20);
        batch.FillRectangle(new RectangleF(left.X, badge.Y - 1.5f, right.X - left.X, badge.Height + 3f), ring);
        batch.FillCircle(left, radius, UiPalette.WindowFill, 20);
        batch.FillCircle(right, radius, UiPalette.WindowFill, 20);
        batch.FillRectangle(new RectangleF(left.X, badge.Y, right.X - left.X, badge.Height), UiPalette.WindowFill);
    }

    /// <summary>The XP strip across the cluster width, framed and ticked in tenths so it reads even at 0%.</summary>
    private static void DrawXpBar(GeometryBatch batch, float startX, float totalWidth, float xpY, float ratio)
    {
        float xpRatio = Math.Clamp(ratio, 0f, 1f);
        RectangleF track = new(startX, xpY, totalWidth, ProgressStripHeight);
        batch.FillRectangle(new RectangleF(track.X - 1f, track.Y - 1f, track.Width + 2f, track.Height + 2f), UiPalette.BarRim);
        batch.FillRectangle(track, UiPalette.BarTrack);
        if (xpRatio > 0.004f)
        {
            batch.FillRectangle(new RectangleF(startX, xpY, totalWidth * xpRatio, ProgressStripHeight), UiPalette.XpFill);
            batch.FillRectangle(new RectangleF(startX, xpY, totalWidth * xpRatio, 2f), UiPalette.BarHighlight);
        }

        for (int i = 1; i < 10; i++)
        {
            float x = MathF.Floor(startX + (totalWidth * i * 0.1f));
            batch.FillRectangle(new RectangleF(x, xpY + 1f, 1f, ProgressStripHeight - 2f), UiPalette.XpTick);
        }

        batch.DrawRectangle(track, UiPalette.BorderSubtle, 1f);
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

    /// <summary>Rectangles of the vitals row; one computation shared by the geometry and text passes.</summary>
    private readonly struct VitalsRects
    {
        public readonly RectangleF Badge;
        public readonly RectangleF Hp;
        public readonly RectangleF Mp;
        public readonly RectangleF Stamina;
        public readonly RectangleF Food;
        public readonly RectangleF Rest;

        private VitalsRects(RectangleF badge, RectangleF hp, RectangleF mp, RectangleF stamina, RectangleF food, RectangleF rest)
        {
            this.Badge = badge;
            this.Hp = hp;
            this.Mp = mp;
            this.Stamina = stamina;
            this.Food = food;
            this.Rest = rest;
        }

        // [badge] [HP ........][MP ......] [food] [rest]
        //         [stamina ..............]
        public static VitalsRects Compute(float startX, float totalWidth, float barsY)
        {
            const float gap = UiMetrics.Space2;
            float barsX = startX + BadgeWidth + gap;
            float available = totalWidth - BadgeWidth - (gap * 4f);
            float hpW = MathF.Floor(available * 0.36f);
            float mpW = MathF.Floor(available * 0.30f);
            float sideW = MathF.Floor((totalWidth - BadgeWidth - hpW - mpW - (gap * 4f)) * 0.5f);
            float mpX = barsX + hpW + gap;
            float foodX = mpX + mpW + gap;
            float restX = startX + totalWidth - sideW;
            float sideY = barsY + MathF.Floor((MainBarHeight + ThinBarGap + ThinBarHeight - SideBarHeight) * 0.5f);
            return new VitalsRects(
                new RectangleF(startX, barsY + 2f, BadgeWidth, RowHeight - 6f),
                new RectangleF(barsX, barsY, hpW, MainBarHeight),
                new RectangleF(mpX, barsY, mpW, MainBarHeight),
                new RectangleF(barsX, barsY + MainBarHeight + ThinBarGap, hpW + gap + mpW, ThinBarHeight),
                new RectangleF(foodX, sideY, sideW, SideBarHeight),
                new RectangleF(restX, sideY, sideW, SideBarHeight));
        }
    }
}
