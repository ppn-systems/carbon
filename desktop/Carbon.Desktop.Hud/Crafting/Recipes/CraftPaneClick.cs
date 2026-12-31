// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>What a click in the recipe pane asks for: a craft, the recipe of an ingredient, or nothing further.</summary>
internal readonly record struct CraftPaneClick(ushort CraftRecipeId = 0, ushort CraftQuantity = 0, uint IngredientItemId = 0);
