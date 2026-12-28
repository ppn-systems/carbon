// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Crafting;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The foot of the chosen recipe: how many crafts, the fee, why none is possible and the button.</summary>
internal sealed class CraftFootView
{
    private readonly CraftingText _text = new();
    private readonly CachedLabel<int> _quantity = new();

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in PlayerModalLayout layout, CraftRecipePane pane, CraftingRecipe recipe, Vector2? mouse, bool pointerDown)
    {
        RectangleF pin = GetPinRect(in layout);
        UiButton.Draw(spriteBatch, skin, in pin, UiButtonKind.Secondary, UiButton.Resolve(in pin, mouse, pointerDown, pane.CanPin(recipe.Id)));
        if (pane.Marks.IsPinned(recipe.Id))
        {
            skin.DrawEdge(spriteBatch, in pin, UiSide.Bottom, 3f, UiPalette.Ember);
        }

        RectangleF stepper = GetStepperRect(in layout);
        UiStepper.Draw(spriteBatch, skin, in stepper, pane.Quantity, 1, pane.Outlook.Plan.Max, hasMax: true, mouse, pointerDown);
        RectangleF craft = GetCraftButtonRect(in layout);
        UiButton.Draw(spriteBatch, skin, in craft, UiButtonKind.Primary, UiButton.Resolve(in craft, mouse, pointerDown, pane.Outlook.CanCraft));
    }

    /// <summary>Draws the cross before a fee the player cannot pay.</summary>
    public static void DrawCross(
        GeometryBatch batch, NineSliceUiSkin skin, BitmapFont font, IWorldReadModel world, in PlayerModalLayout layout, CraftRecipePane pane)
    {
        if (ShowsFee(pane) && world.LocalPlayerGold < pane.BatchFee)
        {
            MoneyText.DrawCross(batch, FeeAt(skin, font, in layout, pane));
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        BitmapFont font,
        IWorldReadModel world,
        in PlayerModalLayout layout,
        CraftRecipePane pane,
        CraftingRecipe recipe,
        Vector2? mouse,
        bool pointerDown)
    {
        RectangleF stepper = GetStepperRect(in layout);
        UiStepper.DrawText(spriteBatch, font, in stepper, _quantity.Get(pane.Quantity, static q => $"{q}"), GameText.Get("craft.max"));
        RectangleF pin = GetPinRect(in layout);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get(pane.Marks.IsPinned(recipe.Id) ? "craft.unpin" : "craft.pin"), in pin, UiButton.Resolve(in pin, mouse, pointerDown, pane.CanPin(recipe.Id)));
        if (ShowsFee(pane))
        {
            bool affordable = world.LocalPlayerGold >= pane.BatchFee;
            Vector2 at = FeeAt(skin, font, in layout, pane);
            MoneyText.QueueSign(signs, skin, at, diamond: false, affordable);
            MoneyText.DrawText(spriteBatch, skin, font, pane.BatchFee, at, diamond: false, affordable);
        }

        if (!pane.Outlook.CanCraft)
        {
            _ = TwoLineText.Draw(spriteBatch, font, _text.Reason(pane.Outlook.Plan.Block, recipe.Station), GetReasonRect(in layout), UiPalette.DangerText, centered: true);
        }

        RectangleF craft = GetCraftButtonRect(in layout);
        UiButton.DrawLabel(spriteBatch, font, GameText.Get("craft.craft_button"), in craft, UiButton.Resolve(in craft, mouse, pointerDown, pane.Outlook.CanCraft));
    }

    private static bool ShowsFee(CraftRecipePane pane) => pane.Outlook.FeeKnown && pane.Outlook.Fee > 0;

    // The fee ends at the right edge of its box: the sign stands as far before the end as the price is wide.
    private static Vector2 FeeAt(NineSliceUiSkin skin, BitmapFont font, in PlayerModalLayout layout, CraftRecipePane pane)
    {
        RectangleF fee = GetFeeRect(in layout);
        return new Vector2(MathF.Floor(fee.Right - MoneyText.Measure(skin, font, pane.BatchFee)), fee.Y + (fee.Height * 0.5f));
    }
}
