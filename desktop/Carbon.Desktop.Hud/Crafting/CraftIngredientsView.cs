// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The ingredient rows of the chosen recipe: what each takes, what the player has and where the missing come from.</summary>
internal sealed class CraftIngredientsView
{
    private readonly CraftingText _text = new();
    private readonly IngredientSources _sources = new();

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, IWorldReadModel world, in PlayerModalLayout layout, CraftingRecipe recipe, Vector2? mouse)
    {
        for (int i = 0; i < Shown(recipe); i++)
        {
            RectangleF row = GetIngredientRect(in layout, i);
            ItemRow.Draw(spriteBatch, skin, in row, ItemCellState.OfStack(world.Items.Rules, recipe.Ingredients[i].ItemId), mouse is { } over && row.Contains(over), chosen: false);
        }
    }

    public void DrawGeometry(GeometryBatch batch, IWorldReadModel world, IVectorArtLibrary? art, in PlayerModalLayout layout, CraftingRecipe recipe, float time, GraphicsQuality quality)
    {
        for (int i = 0; i < Shown(recipe); i++)
        {
            ItemRow.DrawIcon(batch, art, GetIngredientRect(in layout, i), ItemCellState.OfStack(world.Items.Rules, recipe.Ingredients[i].ItemId), time, quality);
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldReadModel world,
        ReadOnlySpan<ItemSlot> slots,
        in PlayerModalLayout layout,
        CraftRecipePane pane,
        CraftingRecipe recipe)
    {
        for (int i = 0; i < Shown(recipe); i++)
        {
            this.DrawIngredient(spriteBatch, signs, skin, fonts, world, slots, pane, GetIngredientRect(in layout, i), recipe.Ingredients[i], i);
        }
    }

    /// <summary>Gets how many of the recipe's ingredients have a row.</summary>
    internal static int Shown(CraftingRecipe recipe) => Math.Min(recipe.Ingredients.Count, MaxIngredientRows);

    private void DrawIngredient(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldReadModel world,
        ReadOnlySpan<ItemSlot> slots,
        CraftRecipePane pane,
        in RectangleF row,
        in RecipeIngredient ingredient,
        int index)
    {
        int have = PlayerInventoryLayout.CountItem(slots, ingredient.ItemId);
        int stored = world.CountInStorage(ingredient.ItemId);
        int need = pane.BatchNeed(in ingredient);
        bool enough = have + stored >= need;
        MaterialRow.DrawText(
            spriteBatch,
            signs,
            skin,
            fonts.Ui,
            in row,
            world.Items.GetDisplayName(ingredient.ItemId),
            _text.IngredientCount(index, have, stored, need),
            enough,
            enough ? string.Empty : _sources.Of(world.Items, index, ingredient.ItemId),
            quiet: true,
            mutedName: true);
    }
}
