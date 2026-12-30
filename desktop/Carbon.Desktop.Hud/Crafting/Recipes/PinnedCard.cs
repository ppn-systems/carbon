// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>What the tracker says about one pinned recipe.</summary>
internal sealed class PinnedCard
{
    public uint RecipeId;
    public bool Seen;
    public bool Ready;

    /// <summary>The seconds the line is still lit for, since it became ready.</summary>
    public float Lit;
    public string Title = string.Empty;
    public string Meta = string.Empty;
    public int IngredientCount;
    public readonly PinnedIngredient[] Ingredients = new PinnedIngredient[PinnedCards.MaxCells];
}
