// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting.Recipes;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The card of what is under the pointer on the bench: a recipe row's item, or one of the chosen recipe's.</summary>
internal sealed class CraftingPointerCard
{
    private readonly RecipeRows _rows;
    private readonly RecipeBrowser _browser;
    private readonly CraftRecipePane _pane;
    private readonly IWorldInventoryView _inventory;

    internal CraftingPointerCard(RecipeRows rows, RecipeBrowser browser, CraftRecipePane pane, IWorldInventoryView inventory, ItemCardFactory cards)
    {
        _rows = rows;
        _browser = browser;
        _pane = pane;
        _inventory = inventory;
        _card = cards.Card();
    }

    private readonly ItemCardPopup _card;

    /// <summary>Forgets the card, when nothing is hovered.</summary>
    public void Hide() => _card.Hide();

    /// <summary>Draws the card under <paramref name="mouse"/> on top of the window.</summary>
    public void Draw(in HudWindowFrame frame, in PlayerModalLayout layout, Vector2 mouse)
    {
        ItemRules rules = _inventory.Items.Rules;
        if (!_rows.TryGetHovered(mouse, in layout, rules, out uint itemId, out int quantity, out RectangleF anchor) &&
            (!_browser.TryGetChosen(rules, out CraftingRecipe? chosen) ||
             !_pane.TryGetHovered(mouse, in layout, chosen, out itemId, out quantity, out anchor)))
        {
            _card.Hide();
            return;
        }

        _card.RenderUnowned(in frame, itemId, quantity, in anchor);
    }
}
