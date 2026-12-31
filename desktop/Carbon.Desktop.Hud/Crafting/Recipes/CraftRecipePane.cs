// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Profiles;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using static Carbon.Desktop.Hud.Crafting.CraftingModalLayout;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>
/// The right side of the crafting window: the chosen recipe, how many crafts, and what a click there does.
/// </summary>
internal sealed class CraftRecipePane
{
    private int _quantity = 1;
    private CraftOutlook _outlook;
    private readonly IWorldInventoryView _inventory;

    public CraftRecipePane(IWorldInventoryView inventory) => _inventory = inventory;

    /// <summary>Gets the recipe the pane shows.</summary>
    public ushort RecipeId { get; private set; } = 1;

    /// <summary>Gets whether the player chose the recipe; until then the window shows the first one it lists.</summary>
    public bool IsChosen { get; private set; }

    /// <summary>Gets or sets the character's marks, which hold the pinned recipes.</summary>
    public CharacterMarks Marks { get; set; } = new();

    /// <summary>Gets how many crafts the stepper says.</summary>
    internal int Quantity => _quantity;

    /// <summary>Gets where the ingredient rows of the last plan stand.</summary>
    internal IngredientRows Rows { get; } = new();

    /// <summary>Gets what the last plan allows.</summary>
    internal CraftOutlook Outlook => _outlook;

    /// <summary>Gets the fee the chosen quantity takes.</summary>
    public long BatchFee => _outlook.Fee * _quantity;

    /// <summary>Gets the units of <paramref name="ingredient"/> the chosen quantity takes.</summary>
    public int BatchNeed(in RecipeIngredient ingredient) => ingredient.Quantity * _quantity;

    /// <summary>Shows the recipe the list puts first, without counting as the player's choice.</summary>
    public void Suggest(ushort recipeId)
    {
        if (!this.IsChosen)
        {
            this.Show(recipeId);
        }
    }

    public void Select(ushort recipeId)
    {
        this.IsChosen = true;
        this.Show(recipeId);
    }

    private void Show(ushort recipeId)
    {
        if (recipeId != this.RecipeId)
        {
            _quantity = 1;
        }

        this.RecipeId = recipeId;
    }

    /// <summary>Plans the chosen recipe and keeps the quantity within what it allows.</summary>
    public void Plan(CraftPlanner planner, ReadOnlySpan<ItemSlot> slots, CraftingRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(planner);
        _outlook = planner.Outlook(slots, recipe);
        _quantity = Math.Clamp(_quantity, 1, Math.Max(1, _outlook.Plan.Max));
        this.Rows.Plan(_inventory, slots, recipe, _quantity);
    }

    public CraftPaneClick HandleClick(Vector2 mouse, bool shift, in PlayerModalLayout layout, CraftingRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        int max = Math.Max(1, _outlook.Plan.Max);
        RectangleF stepper = GetStepperRect(in layout);
        int step = shift ? UiStepper.ShiftStep : 1;
        switch (UiStepper.HitTest(in stepper, hasMax: true, mouse))
        {
            case UiStepperPart.Minus:
                _quantity = Math.Max(1, _quantity - step);
                return default;
            case UiStepperPart.Plus:
                _quantity = Math.Min(max, _quantity + step);
                return default;
            case UiStepperPart.Max:
                _quantity = max;
                return default;
            case UiStepperPart.None:
            default:
                break;
        }

        if (GetPinRect(in layout).Contains(mouse))
        {
            _ = this.Marks.TryTogglePin(recipe.Id);
            return default;
        }

        for (int i = 0; i < Math.Min(recipe.Ingredients.Count, MaxIngredientRows); i++)
        {
            if (this.Rows.Rect(in layout, i).Contains(mouse))
            {
                return new CraftPaneClick(IngredientItemId: recipe.Ingredients[i].ItemId);
            }
        }

        return GetCraftButtonRect(in layout).Contains(mouse) && _outlook.CanCraft
            ? new CraftPaneClick((ushort)recipe.Id, (ushort)_quantity)
            : default;
    }

    public void CollectFocus(HudFocusTargets targets, in PlayerModalLayout layout, CraftingRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(recipe);
        for (int i = 0; i < Math.Min(recipe.Ingredients.Count, MaxIngredientRows); i++)
        {
            targets.Add(this.Rows.Rect(in layout, i));
        }

        RectangleF stepper = GetStepperRect(in layout);
        if (UiStepper.CanLower(_quantity, 1))
        {
            targets.AddFixed(UiStepper.MinusRect(in stepper));
        }

        if (UiStepper.CanRaise(_quantity, _outlook.Plan.Max))
        {
            targets.AddFixed(UiStepper.PlusRect(in stepper, hasMax: true));
            targets.AddFixed(UiStepper.MaxRect(in stepper));
        }

        if (this.CanPin(recipe.Id))
        {
            targets.AddFixed(GetPinRect(in layout));
        }

        if (_outlook.CanCraft)
        {
            targets.AddFixed(GetCraftButtonRect(in layout));
        }
    }

    /// <summary>Gets the item under <paramref name="mouse"/>, for its card.</summary>
    public bool TryGetHovered(Vector2 mouse, in PlayerModalLayout layout, CraftingRecipe recipe, out uint itemId, out int quantity, out RectangleF anchor)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        anchor = GetStageRect(in layout);
        if (anchor.Contains(mouse))
        {
            (itemId, quantity) = (recipe.Output.ItemId, recipe.Output.Quantity);
            return true;
        }

        for (int i = 0; i < Math.Min(recipe.Ingredients.Count, MaxIngredientRows); i++)
        {
            anchor = this.Rows.Rect(in layout, i);
            if (anchor.Contains(mouse))
            {
                (itemId, quantity) = (recipe.Ingredients[i].ItemId, recipe.Ingredients[i].Quantity);
                return true;
            }
        }

        (itemId, quantity) = (0U, 0);
        return false;
    }

    /// <summary>Gets whether the recipe can be pinned or unpinned.</summary>
    internal bool CanPin(uint recipeId) => this.Marks.IsPinned(recipeId) || this.Marks.Pins.Count < CharacterMarks.MaxPins;
}
