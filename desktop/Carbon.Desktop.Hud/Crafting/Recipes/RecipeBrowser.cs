// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Crafting.Recipes;

/// <summary>
/// What the crafting window lists and which recipe it shows: the category, the ready filter and the search, the order of the
/// recipes that pass them (<see cref="CraftList"/>) and the chosen one, which the list scrolls to.
/// </summary>
internal sealed class RecipeBrowser
{
    private readonly CraftRecipePane _pane;
    private readonly CraftPlanner _planner;
    private readonly RecipeSearch _search = new();
    private readonly ItemSlot[] _bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
    private readonly Func<int, int> _rank;
    private IWorldReadModel? _world;
    private bool _reveal;

    /// <summary>Creates the browser of a window whose right side is <paramref name="pane"/>, which holds the chosen recipe.</summary>
    public RecipeBrowser(CraftRecipePane pane, CraftPlanner planner, TextFieldBuffer searchInput)
    {
        ArgumentNullException.ThrowIfNull(pane);
        ArgumentNullException.ThrowIfNull(planner);
        ArgumentNullException.ThrowIfNull(searchInput);
        _pane = pane;
        _planner = planner;
        this.SearchInput = searchInput;
        _rank = this.RankOf;
    }

    /// <summary>Gets the search box; its focus is what makes the keyboard type into it.</summary>
    public TextFieldBuffer SearchInput { get; }

    /// <summary>Gets the recipes that pass the filters, in order.</summary>
    public CraftList List { get; } = new();

    /// <summary>Gets the open category.</summary>
    public CraftingCategory Category { get; private set; }

    /// <summary>Gets the station whose recipes alone are listed, or <see langword="null"/> for every recipe.</summary>
    public CraftingStation? Station { get; private set; }

    /// <summary>Gets whether only what can be made now is listed.</summary>
    public bool ReadyOnly { get; private set; }

    /// <summary>Gets the bag as <see cref="Refresh"/> last copied it.</summary>
    public ReadOnlySpan<ItemSlot> Bag => _bag;

    /// <summary>Orders the recipes afresh: the window was opened.</summary>
    public void Open() => this.List.Invalidate();

    public void Show(CraftingCategory category) => this.Category = category;

    public void ToggleReadyOnly() => this.ReadyOnly = !this.ReadyOnly;

    /// <summary>
    /// Lists only what <paramref name="station"/> makes, with the other filters cleared, or every recipe again for
    /// <see langword="null"/>.
    /// </summary>
    public void ShowStation(CraftingStation? station)
    {
        this.Station = station;
        if (station is null)
        {
            return;
        }

        this.Category = CraftingCategory.All;
        this.ReadyOnly = false;
        this.SearchInput.Clear();
        _ = this.List.Range.MoveTo(0);
    }

    /// <summary>Lists every recipe again once the player has left the station listed; the window stays.</summary>
    public void LeaveStationOutOfReach(IWorldReadModel world)
    {
        if (this.Station is { } station && !_planner.IsStationInReach(world, station))
        {
            this.Station = null;
        }
    }

    /// <summary>Shows <paramref name="recipeId"/> in the right pane and scrolls the list to it.</summary>
    public void Select(ushort recipeId)
    {
        _pane.Select(recipeId);
        _reveal = true;
    }

    /// <summary>Shows the recipe of <paramref name="row"/>, which is where the pointer is.</summary>
    public void Choose(ItemRules rules, int row) => _pane.Select((ushort)rules.Recipes.All[this.List[row]].Id);

    public bool TryGetChosen(ItemRules rules, [NotNullWhen(true)] out CraftingRecipe? chosen) => rules.Recipes.TryGet(_pane.RecipeId, out chosen);

    /// <summary>
    /// Shows the recipe that makes the item, with the filters cleared. A raw material and an item only a furnace makes have
    /// none here.
    /// </summary>
    public void SelectRecipeOf(IWorldReadModel world, uint itemId)
    {
        ArgumentNullException.ThrowIfNull(world);
        ReadOnlySpan<CraftingRecipe> recipes = world.Items.Rules.Recipes.All;
        for (int i = 0; i < recipes.Length; i++)
        {
            if (recipes[i].Output.ItemId != itemId || !IsMadeHere(recipes[i]))
            {
                continue;
            }

            this.Category = CraftingCategory.All;
            this.ReadyOnly = false;
            if (this.Station != recipes[i].Station)
            {
                this.Station = null;
            }

            this.SearchInput.Clear();
            this.Select((ushort)recipes[i].Id);
            this.Refresh(world);
            return;
        }
    }

    /// <summary>Gets how many recipes the window can list without any filter.</summary>
    public static int Total(ItemRules rules, CraftingStation? station = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ReadOnlySpan<CraftingRecipe> recipes = rules.Recipes.All;
        int total = 0;
        for (int i = 0; i < recipes.Length; i++)
        {
            total += IsListed(recipes[i], station) ? 1 : 0;
        }

        return total;
    }

    /// <summary>Copies the bag, and orders the list again when a filter or the tables changed.</summary>
    public void Refresh(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _world = world;
        world.CopyInventorySlots(_bag);
        _ = _search.SetQuery(this.SearchInput.Text);
        ItemRules rules = world.Items.Rules;
        (object?, int, int, CraftingStation?, bool, string) key =
            (rules.Recipes, GameText.Current.Version, (int)this.Category, this.Station, this.ReadyOnly, this.SearchInput.Text);
        if (this.List.Refresh(key, rules.Recipes.All.Length, _rank) && !_reveal)
        {
            this.KeepChoiceListed(rules);
        }

        if (this.List.Count > 0 && !_pane.IsChosen)
        {
            _pane.Suggest((ushort)rules.Recipes.All[this.List[0]].Id);
        }

        this.List.Range.Resize(this.List.Count, CraftingModalLayout.VisibleRows);
        if (_reveal)
        {
            _reveal = false;
            int chosen = this.ChosenRow(rules);
            if (chosen >= 0)
            {
                _ = this.List.Range.Reveal(chosen);
            }
        }
    }

    // Furnace recipes are smelted over time in a placed furnace's own window, never crafted here (ADR-053).
    private static bool IsMadeHere(CraftingRecipe recipe) => recipe.Station != CraftingStation.Furnace;

    private static bool IsListed(CraftingRecipe recipe, CraftingStation? station) =>
        IsMadeHere(recipe) && (station is null || recipe.Station == station);

    // The row of the chosen recipe, or -1 when a filter hides it.
    private int ChosenRow(ItemRules rules) =>
        this.TryGetChosen(rules, out CraftingRecipe? chosen) ? this.List.RowOf(rules.Recipes.All.IndexOf(chosen)) : -1;

    // A filter hid the chosen recipe: the first one left stands in for it.
    private void KeepChoiceListed(ItemRules rules)
    {
        if (this.ChosenRow(rules) < 0 && this.List.Count > 0)
        {
            this.Choose(rules, 0);
        }
    }

    // What can be made stands first, what lacks material last; -1 leaves the recipe out.
    private int RankOf(int index)
    {
        ItemRules rules = _world!.Items.Rules;
        CraftingRecipe recipe = rules.Recipes.All[index];
        if (!IsListed(recipe, this.Station) ||
            !this.InCategory(rules, recipe) ||
            !_search.Matches(_world.Items, index) ||
            (this.ReadyOnly && !CraftStock.CanCraft(_world, _bag, recipe)))
        {
            return -1;
        }

        return _planner.Outlook(_world, _bag, recipe).Plan.Block switch
        {
            CraftBlock.None => 0,
            CraftBlock.Materials => 2,
            CraftBlock.Station or CraftBlock.Gold or CraftBlock.Room or _ => 1,
        };
    }

    private bool InCategory(ItemRules rules, CraftingRecipe recipe)
    {
        if (this.Category == CraftingCategory.All)
        {
            return true;
        }

        if (!rules.Items.TryGet(recipe.Output.ItemId, out ItemArchetype? def))
        {
            return false;
        }

        return this.Category switch
        {
            CraftingCategory.Weapons => def.Category == ItemCategory.Weapon,
            CraftingCategory.Armor => def.Category == ItemCategory.Armor,
            CraftingCategory.Tools => def.Category == ItemCategory.Tool,
            CraftingCategory.Build => def.Category == ItemCategory.Placeable ||
                (def.Category == ItemCategory.Tool && (def.Capabilities & ToolCapabilities.Build) != 0),
            CraftingCategory.Potions => def.Category == ItemCategory.Consumable,
            CraftingCategory.All or _ => true,
        };
    }
}
