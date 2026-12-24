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
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Survival.Components;

namespace Carbon.Desktop.Hud.Vitals;

/// <summary>
/// The food and rest tiles beside the bars (ADR-018) and the caption pill above them. A tile is a glyph over a fill that
/// rises with the need; the words come only while the player is hungry, tired, sick, eating, resting or creative.
/// </summary>
internal sealed class NeedTilePainter
{
    private const float PillPad = 6f;
    private const float GlyphTop = 7f;

    private static readonly ColorRgba s_food = new(217, 138, 53);
    private static readonly ColorRgba s_rest = new(125, 107, 214);
    private static readonly ColorRgba s_track = new(6, 8, 12, 220);
    private static readonly ColorRgba s_surface = new(255, 255, 255, 80);
    private static readonly ColorRgba s_shade = new(0, 0, 0, 70);
    private static readonly ColorRgba s_glyph = new(236, 240, 245);
    private static readonly ColorRgba s_glyphIdle = new(152, 163, 180, 150);
    private static readonly ColorRgba s_glyphShadow = new(6, 8, 12, 170);

    private readonly CachedText _restLabel = new();
    private readonly CachedText _hungerLabel = new();

    internal static void DrawGeometry(GeometryBatch batch, IWorldCombatView world, VitalsDisplayState? display, in VitalsRatios raw, in VitalsLayout r)
    {
        RectangleF food = r.Food;
        RectangleF rest = r.Rest;
        if (world.IsLocalPlayerCreative)
        {
            DrawTile(batch, in food, 0f, s_food, NeedGlyphs.Drumstick, s_glyphIdle);
            DrawTile(batch, in rest, 0f, s_rest, NeedGlyphs.Moon, s_glyphIdle);
            return;
        }

        DrawTile(batch, in food, display?.Food ?? raw.Food, world.LocalPlayerFoodPoisoned ? UiPalette.PoisonFill : s_food, NeedGlyphs.Drumstick, s_glyph);
        float eating = world.LocalPlayerEatProgress;
        if (eating >= 0f)
        {
            batch.FillRectangle(new RectangleF(food.X, food.Bottom - 3f, MathF.Round(food.Width * Math.Clamp(eating, 0f, 1f)), 3f), UiPalette.ProgressOverlay);
        }

        DrawTile(batch, in rest, display?.Rest ?? raw.Rest, s_rest, NeedGlyphs.Moon, s_glyph);
        if (world.LocalPlayerRestMode != RestMode.None)
        {
            batch.FillRectangle(new RectangleF(rest.X, rest.Y, rest.Width, 2f), UiPalette.RestModeGlow);
        }
    }

    /// <summary>Draws the pill's plate, sized to its words. Nothing shows while there is nothing to say.</summary>
    internal void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, BitmapFont font, IWorldCombatView world, in VitalsLayout r)
    {
        if (this.Caption(world) is { } caption)
        {
            RectangleF pill = PillFor(font, caption, in r);
            HudPlate.Draw(spriteBatch, skin, in pill);
        }
    }

    internal void DrawText(SpriteBatch spriteBatch, BitmapFont font, IWorldCombatView world, in VitalsLayout r)
    {
        if (this.Caption(world) is { } caption)
        {
            RectangleF pill = PillFor(font, caption, in r);
            ColorRgba color = world.IsLocalPlayerCreative ? UiPalette.TextWarm : UiPalette.TextPrimary;
            NineSliceUiSkin.DrawCenteredTruncatedText(spriteBatch, font, caption, in pill, pill.Width - PillPad, color, UiPalette.TextOutline);
        }
    }

    /// <summary>Gets what the pill says, the most pressing first, or <see langword="null"/> when all is well.</summary>
    internal string? Caption(IWorldCombatView world)
    {
        if (world.IsLocalPlayerCreative)
        {
            return GameText.Get(world.IsLocalPlayerCreativeFlying ? "hud.creative_flying_badge" : "hud.creative_badge");
        }

        HungerState hunger = (HungerState)world.LocalPlayerHungerState;
        RestState tiredness = (RestState)world.LocalPlayerRestState;
        if (world.LocalPlayerFoodPoisoned)
        {
            return this.Hunger("hud.food.sick", world);
        }

        if (hunger >= HungerState.Starving)
        {
            return this.Hunger("hud.food.starving", world);
        }

        if (tiredness >= RestState.Exhausted)
        {
            return this.Rest("hud.rest.exhausted", world);
        }

        if (world.LocalPlayerEatProgress >= 0f)
        {
            return GameText.Get("hud.food.eating");
        }

        if (world.LocalPlayerRestMode != RestMode.None)
        {
            return world.LocalPlayerCosinessLevel switch
            {
                0 => this.Rest(
                    world.LocalPlayerRestMode switch
                    {
                        RestMode.Sitting => "hud.rest.sitting",
                        RestMode.Sleeping => "hud.rest.sleeping",
                        RestMode.SleepingComfortable => "hud.rest.sleeping_comfortable",
                        RestMode.None or _ => "hud.rest.normal",
                    },
                    world),
                1 => GameText.Get("hud.cosiness.warm"),
                2 => GameText.Get("hud.cosiness.cosy"),
                _ => GameText.Get("hud.cosiness.luxurious"),
            };
        }

        if (hunger >= HungerState.UrgentlyHungry)
        {
            return this.Hunger("hud.food.ravenous", world);
        }

        if (tiredness >= RestState.VeryTired)
        {
            return this.Rest("hud.rest.very_tired", world);
        }

        return hunger >= HungerState.Hungry ? this.Hunger("hud.food.hungry", world)
            : tiredness >= RestState.Tired ? this.Rest("hud.rest.tired", world)
            : null;
    }

    private static RectangleF PillFor(BitmapFont font, string caption, in VitalsLayout r) =>
        r.Pill(MathF.Ceiling(font.MeasureString(caption, TextLayoutOptions.Default, 1f).Width) + (PillPad * 2f));

    private static void DrawTile(GeometryBatch batch, in RectangleF rect, float ratio, ColorRgba fill, ReadOnlySpan<ushort> glyph, ColorRgba glyphColor)
    {
        batch.FillRectangle(new RectangleF(rect.X - 1f, rect.Y - 1f, rect.Width + 2f, rect.Height + 2f), MeterPainter.Rim);
        batch.FillRectangle(in rect, s_track);
        float height = MathF.Round(rect.Height * Math.Clamp(ratio, 0f, 1f));
        if (height >= 1f)
        {
            batch.FillRectangle(new RectangleF(rect.X, rect.Bottom - height, rect.Width, height), fill);
            batch.FillRectangle(new RectangleF(rect.X, rect.Bottom - height, rect.Width, 1f), s_surface);
            batch.FillRectangle(new RectangleF(rect.Right - 3f, rect.Bottom - height, 3f, height), s_shade);
        }

        float x = rect.X + ((rect.Width - NeedGlyphs.Size) * 0.5f);
        float y = rect.Y + GlyphTop;
        NeedGlyphs.Draw(batch, glyph, x + 1f, y + 1f, s_glyphShadow);
        NeedGlyphs.Draw(batch, glyph, x, y, glyphColor);
    }

    private string Hunger(string key, IWorldCombatView world) =>
        _hungerLabel.Format(key, new TextArg("pct", Percent(world.LocalPlayerFood, world.LocalPlayerMaxFood)));

    private string Rest(string key, IWorldCombatView world) =>
        _restLabel.Format(key, new TextArg("pct", Percent(world.LocalPlayerRest, world.LocalPlayerMaxRest)));

    private static int Percent(float value, float max) => (int)MathF.Round(100f * Math.Clamp(value / MathF.Max(1f, max), 0f, 1f));
}
