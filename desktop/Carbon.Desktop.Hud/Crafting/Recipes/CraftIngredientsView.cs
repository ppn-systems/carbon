// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Labels;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>
/// The ingredient rows of the chosen recipe: what each takes, what the player has and where the missing come from. Where
/// they stand is <see cref="IngredientRows"/>.
/// </summary>
internal sealed class CraftIngredientsView
{
    private readonly CraftingText _text = new();

    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in PlayerModalLayout layout, IngredientRows rows, Vector2? mouse)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            RectangleF row = rows.Rect(in layout, i);
            UiRow.Draw(spriteBatch, skin, in row, mouse is { } over && row.Contains(over), chosen: false);
        }
    }

    public static void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView inventory,
        IVectorArtLibrary? art,
        in PlayerModalLayout layout,
        CraftingRecipe recipe,
        IngredientRows rows,
        float time,
        GraphicsQuality quality)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            RectangleF line = IngredientRows.NameLine(rows.Rect(in layout, i));
            ItemRow.DrawIcon(batch, art, in line, ItemCellState.OfStack(inventory.Items.Rules, recipe.Ingredients[i].ItemId), time, quality);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldInventoryView inventory,
        ReadOnlySpan<ItemSlot> slots,
        in PlayerModalLayout layout,
        CraftRecipePane pane,
        CraftingRecipe recipe)
    {
        for (int i = 0; i < pane.Rows.Count; i++)
        {
            RectangleF row = pane.Rows.Rect(in layout, i);
            RectangleF line = IngredientRows.NameLine(in row);
            bool tall = pane.Rows.IsTall(in layout, i);
            // A compact row says as much of the source as fits beside the name; a tall one has lines of its own for it.
            this.DrawIngredient(spriteBatch, signs, skin, fonts, inventory, slots, pane, in line, recipe.Ingredients[i], i, tall ? string.Empty : pane.Rows.Source(i));
            if (tall)
            {
                _ = TwoLineText.Draw(spriteBatch, fonts.Ui, pane.Rows.Source(i), IngredientRows.SourceLines(in row), UiPalette.TextMuted);
            }
        }
    }

    private void DrawIngredient(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldInventoryView inventory,
        ReadOnlySpan<ItemSlot> slots,
        CraftRecipePane pane,
        in RectangleF row,
        in RecipeIngredient ingredient,
        int index,
        string note)
    {
        HeldStock held = HeldStock.Of(inventory, slots, ingredient.ItemId);
        int need = pane.BatchNeed(in ingredient);
        bool enough = held.Total >= need;
        MaterialRow.DrawText(
            spriteBatch,
            signs,
            skin,
            fonts.Ui,
            in row,
            inventory.Items.GetDisplayName(ingredient.ItemId),
            _text.IngredientCount(index, held.Bag, held.Stored, need),
            enough,
            note,
            quiet: true,
            mutedName: true);
    }
}
