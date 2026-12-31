// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>A row of the recipe list that shows: its place among the shown rows, its rectangle and its recipe.</summary>
internal readonly record struct ShownRecipe(int Shown, RectangleF Rect, CraftingRecipe Recipe);
