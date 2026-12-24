// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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

/// <summary>The food and rest tiles beside the bars, or the creative badge in their place (ADR-018).</summary>
internal sealed class NeedTilePainter
{
    private readonly CachedText _restLabel = new();
    private readonly CachedText _hungerLabel = new();

    internal static void DrawGeometry(GeometryBatch batch, IWorldCombatView world, VitalsDisplayState? display, in VitalsRatios raw, in VitalsLayout r)
    {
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
            MeterPainter.Draw(batch, in r.Food, foodRatio, foodRatio, foodFill);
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
            MeterPainter.Draw(batch, in r.Rest, restRatio, restRatio, restFill);
            if (world.LocalPlayerRestMode != RestMode.None)
            {
                batch.FillRectangle(new RectangleF(r.Rest.X, r.Rest.Y, r.Rest.Width, 3f), UiPalette.RestModeGlow);
            }
        }
    }

    internal void DrawText(SpriteBatch spriteBatch, BitmapFont captionFont, IWorldCombatView world, in VitalsLayout r)
    {
        ColorRgba black = UiPalette.TextOutline;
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
