// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>Draws the chosen recipe of <see cref="CraftRecipePane"/>: its head, ingredients and foot.</summary>
internal sealed class CraftPaneView
{
    private readonly CraftHeadView _head = new();
    private readonly CraftIngredientsView _ingredients = new();
    private readonly CraftFootView _foot = new();

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        in PlayerModalLayout layout,
        CraftRecipePane pane,
        CraftingRecipe recipe,
        Vector2? mouse,
        bool pointerDown)
    {
        UiSurface.DrawCard(spriteBatch, skin, GetRightPaneRect(in layout));
        CraftHeadView.DrawSkin(spriteBatch, skin, world, in layout, pane, recipe, mouse, pointerDown);
        _ingredients.DrawSkin(spriteBatch, skin, world, in layout, recipe, mouse);
        CraftFootView.DrawSkin(spriteBatch, skin, in layout, pane, mouse, pointerDown);
    }

    public void DrawGeometry(GeometryBatch batch, IWorldReadModel world, IVectorArtLibrary? art, in PlayerModalLayout layout, CraftingRecipe recipe, float time, GraphicsQuality quality)
    {
        CraftHeadView.DrawGeometry(batch, world, art, in layout, recipe, time, quality);
        _ingredients.DrawGeometry(batch, world, art, in layout, recipe, time, quality);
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
        CraftingRecipe recipe,
        Vector2? mouse,
        bool pointerDown)
    {
        _head.DrawText(spriteBatch, fonts.Ui, world, slots, in layout, pane, recipe, mouse, pointerDown);
        _ingredients.DrawText(spriteBatch, signs, skin, fonts, world, slots, in layout, pane, recipe);
        _foot.DrawText(spriteBatch, signs, skin, fonts.Ui, world, in layout, pane, recipe, mouse, pointerDown);
    }
}
