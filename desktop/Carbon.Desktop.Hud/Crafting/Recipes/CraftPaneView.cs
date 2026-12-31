// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.ItemCells.Stage;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>Draws the chosen recipe of <see cref="CraftRecipePane"/>: its head, ingredients and foot.</summary>
internal sealed class CraftPaneView
{
    private readonly CraftHeadView _head = new();
    private readonly CraftIngredientsView _ingredients = new();
    private readonly CraftFootView _foot = new();

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        in PlayerModalLayout layout,
        CraftRecipePane pane,
        CraftingRecipe recipe,
        Vector2? mouse,
        bool pointerDown)
    {
        UiSurface.DrawCard(spriteBatch, skin, GetRightPaneRect(in layout));
        CraftHeadView.DrawSkin(spriteBatch, skin, in layout);
        CraftIngredientsView.DrawSkin(spriteBatch, skin, in layout, pane.Rows, mouse);
        CraftFootView.DrawSkin(spriteBatch, skin, in layout, pane, recipe, mouse, pointerDown);
    }

    /// <summary>Forgets what was made: the window was opened.</summary>
    public void Forget() => _head.Forget();

    public void DrawGeometry(
        GeometryBatch batch,
        IWorldInventoryView inventory,
        IVectorArtLibrary? art,
        in PlayerModalLayout layout,
        CraftingRecipe recipe,
        IngredientRows rows,
        ReadOnlySpan<ItemSlot> slots,
        float time,
        in ThingStageStyle style)
    {
        _head.DrawGeometry(batch, inventory, art, in layout, recipe, slots, time, in style);
        CraftIngredientsView.DrawGeometry(batch, inventory, art, in layout, recipe, rows, time, style.Sheen);
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        UiGlyphQueue signs,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        IWorldEconomyView economy, IWorldInventoryView inventory,
        ReadOnlySpan<ItemSlot> slots,
        in PlayerModalLayout layout,
        CraftRecipePane pane,
        CraftingRecipe recipe,
        Vector2? mouse,
        bool pointerDown)
    {
        _head.DrawText(spriteBatch, fonts.Ui, inventory, slots, in layout, recipe, pane.Outlook.InReach);
        _ingredients.DrawText(spriteBatch, signs, skin, fonts, inventory, slots, in layout, pane, recipe);
        _foot.DrawText(spriteBatch, signs, skin, fonts.Ui, economy, in layout, pane, recipe, mouse, pointerDown);
    }
}
