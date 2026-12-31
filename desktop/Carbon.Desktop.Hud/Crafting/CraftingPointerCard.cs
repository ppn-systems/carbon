// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting.Recipes;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The card of what is under the pointer on the bench: a recipe row's item, or one of the chosen recipe's.</summary>
internal sealed class CraftingPointerCard(RecipeRows rows, RecipeBrowser browser, CraftRecipePane pane)
{
    private readonly ItemCardPopup _card = new();

    /// <summary>Forgets the card, when nothing is hovered.</summary>
    public void Hide() => _card.Hide();

    /// <summary>Draws the card under <paramref name="mouse"/> on top of the window.</summary>
    public void Draw(in HudWindowFrame frame, in PlayerModalLayout layout, Vector2 mouse)
    {
        ItemRules rules = frame.World.Items.Rules;
        if (!rows.TryGetHovered(mouse, in layout, rules, out uint itemId, out int quantity, out RectangleF anchor) &&
            (!browser.TryGetChosen(rules, out CraftingRecipe? chosen) ||
             !pane.TryGetHovered(mouse, in layout, chosen, out itemId, out quantity, out anchor)))
        {
            _card.Hide();
            return;
        }

        _card.RenderUnowned(in frame, itemId, quantity, in anchor);
    }
}
