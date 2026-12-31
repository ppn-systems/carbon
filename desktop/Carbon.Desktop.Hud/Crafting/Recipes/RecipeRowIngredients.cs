// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Interface;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>
/// The small ingredient icons of a row whose result another listed recipe also makes, so the two can be told apart: in
/// full colour what the player holds enough of, faded what is short. They end inside the row, on its second line.
/// </summary>
internal static class RecipeRowIngredients
{
    /// <summary>Icons a row shows at most.</summary>
    public const int Most = 4;

    /// <summary>The side of one icon.</summary>
    public const float Side = 16f;

    /// <summary>The space between two icons.</summary>
    public const float Gap = 2f;

    /// <summary>The space from the last icon to the row's right end.</summary>
    public const float End = 6f;

    private const float Foot = 3f;
    private const byte MissingAlpha = 102;

    private static readonly ColorRgba s_ground = new(255, 255, 255, 18);

    /// <summary>Gets how much of the row's right end the icons of <paramref name="recipe"/> take.</summary>
    public static float Room(CraftingRecipe recipe)
    {
        int count = Count(recipe);
        return End + (count * Side) + ((count - 1) * Gap) + Gap;
    }

    /// <summary>Gets where the icon of ingredient <paramref name="index"/> stands.</summary>
    public static RectangleF IconRect(in RectangleF row, CraftingRecipe recipe, int index)
    {
        int count = Count(recipe);
        float left = row.Right - End - (count * Side) - ((count - 1) * Gap);
        return new RectangleF(left + (index * (Side + Gap)), row.Bottom - Foot - Side, Side, Side);
    }

    /// <summary>Gets whether the bag and the storage in reach hold one craft's worth of an ingredient.</summary>
    public static bool Holds(IWorldInventoryView inventory, ReadOnlySpan<ItemSlot> bag, in RecipeIngredient ingredient) =>
        HeldStock.Of(inventory, bag, ingredient.ItemId).Total >= ingredient.Quantity;

    /// <summary>Draws the ground of each icon, on which a faded one still has its shape.</summary>
    public static void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF row, CraftingRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(skin);
        for (int i = 0; i < Count(recipe); i++)
        {
            RectangleF box = IconRect(in row, recipe, i);
            skin.DrawFill(spriteBatch, in box, s_ground);
        }
    }

    public static void Draw(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        IWorldInventoryView inventory,
        ReadOnlySpan<ItemSlot> bag,
        in RectangleF row,
        CraftingRecipe recipe,
        float time,
        GraphicsQuality quality)
    {
        if (art is null)
        {
            return;
        }

        for (int i = 0; i < Count(recipe); i++)
        {
            RecipeIngredient ingredient = recipe.Ingredients[i];
            if (!art.TryGetItem(ingredient.ItemId, out CompiledItemVectorArt? icon))
            {
                continue;
            }

            RectangleF box = IconRect(in row, recipe, i);
            byte alpha = Holds(inventory, bag, in ingredient) ? byte.MaxValue : MissingAlpha;
            InterfaceArt.Gear(batch, icon, new Vector2(box.X + (Side * 0.5f), box.Y + (Side * 0.5f)), Side, 0, default, time, quality, alpha);
        }
    }

    private static int Count(CraftingRecipe recipe) => Math.Min(recipe.Ingredients.Count, Most);
}
