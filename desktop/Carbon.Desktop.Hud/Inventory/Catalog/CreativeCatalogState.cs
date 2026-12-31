// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Inventory.Catalog;

/// <summary>
/// Holds search text, active tab, scroll row, scrollbar drag state, and Creative cursor pickup state with cached
/// filtered catalog results rebuilt only when inputs or locale change (zero per-frame heap allocation, ADR-078).
/// </summary>
internal sealed class CreativeCatalogState
{
    internal const int GridColumns = 9;
    internal const int GridRows = 5;
    internal const int VisibleSlots = GridColumns * GridRows;

    private readonly List<ItemCatalogEntry> _filtered = new(128);
    private ItemCatalog? _cachedCatalog;
    private CreativeCatalogCategory _cachedCategory = (CreativeCatalogCategory)255;
    private string _cachedQuery = string.Empty;
    private int _cachedLocaleVersion = -1;

    /// <summary>Creates the catalogue's state; a new search starts at the top.</summary>
    public CreativeCatalogState() => this.SearchInput.Typed += () => this.ScrollRow = 0;

    /// <summary>Gets the Vietnamese-capable search input box for filtering items.</summary>
    public TextFieldBuffer SearchInput { get; } = new(maxLength: 36);

    /// <summary>Gets or sets the active tab (<see cref="CreativeCatalogCategory.All"/> by default).</summary>
    public CreativeCatalogCategory ActiveCategory { get; set; } = CreativeCatalogCategory.All;

    /// <summary>Gets which grid rows of the filtered items show.</summary>
    internal ScrollRange Rows { get; } = new();

    /// <summary>Gets the catalog's scroll bar, which keeps what it drags.</summary>
    internal UiScrollBar ScrollBar { get; } = new();

    /// <summary>Gets or sets the top visible grid row index.</summary>
    public int ScrollRow
    {
        get => this.Rows.First;
        set => _ = this.Rows.MoveTo(value);
    }

    /// <summary>Gets whether the active tab is the 42-slot Survival Inventory view.</summary>
    public bool IsSurvivalTab => this.ActiveCategory == CreativeCatalogCategory.SurvivalInventory;

    /// <summary>Gets or sets the catalog item currently held on the cursor (<c>0</c> = none).</summary>
    public ushort CarriedItemId { get; set; }

    /// <summary>Gets or sets the stack count held on the Creative cursor.</summary>
    public ushort CarriedQuantity { get; set; }

    /// <summary>Gets the total number of rows in the current filtered result.</summary>
    public int TotalRows => (_filtered.Count + GridColumns - 1) / GridColumns;

    /// <summary>Clears any Creative cursor item without sending a drop.</summary>
    public void ClearCarried()
    {
        this.CarriedItemId = 0;
        this.CarriedQuantity = 0;
    }

    /// <summary>Clamps <see cref="ScrollRow"/> within valid bounds.</summary>
    public void ScrollBy(int deltaRows) => _ = this.Rows.Step(deltaRows);

    /// <summary>Returns the cached filtered catalog items, rebuilding only when catalog, category, query, or locale changes.</summary>
    public IReadOnlyList<ItemCatalogEntry> GetFilteredItems(ItemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        int localeVersion = GameText.Current.Version;
        // Compared as spans: this is asked for every cell of every frame, and trimming a string makes one.
        ReadOnlySpan<char> typed = this.SearchInput.Text.AsSpan().Trim();
        if (ReferenceEquals(_cachedCatalog, catalog) &&
            _cachedCategory == this.ActiveCategory &&
            typed.SequenceEqual(_cachedQuery) &&
            _cachedLocaleVersion == localeVersion)
        {
            return _filtered;
        }

        _cachedCatalog = catalog;
        _cachedCategory = this.ActiveCategory;
        string query = typed.ToString();
        _cachedQuery = query;
        _cachedLocaleVersion = localeVersion;
        _filtered.Clear();

        if (this.ActiveCategory == CreativeCatalogCategory.SurvivalInventory)
        {
            this.Rows.Resize(0, GridRows);
            return _filtered;
        }

        ReadOnlySpan<ItemCatalogEntry> all = catalog.All;
        for (int i = 0; i < all.Length; i++)
        {
            ItemCatalogEntry entry = all[i];
            if (!MatchesCategory(entry, this.ActiveCategory))
            {
                continue;
            }

            if (query.Length > 0)
            {
                string localized = GameText.ItemName(entry.Code, entry.Name);
                if (!localized.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !entry.Code.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
            }

            _filtered.Add(entry);
        }

        this.Rows.Resize(this.TotalRows, GridRows);
        return _filtered;
    }

    internal static bool MatchesCategory(ItemCatalogEntry entry, CreativeCatalogCategory tab) => tab switch
    {
        CreativeCatalogCategory.All => true,
        CreativeCatalogCategory.WeaponsAndTools => entry.Category is ItemCategory.Weapon or ItemCategory.Tool,
        CreativeCatalogCategory.ArmorAndAccessories => entry.Category is ItemCategory.Armor or ItemCategory.Accessory,
        CreativeCatalogCategory.BuildingAndStations => entry.Category == ItemCategory.Placeable,
        CreativeCatalogCategory.MaterialsAndOres => entry.Category == ItemCategory.Resource,
        CreativeCatalogCategory.FoodAndAlchemy => entry.Category == ItemCategory.Consumable && !IsScrollOrTome(entry),
        CreativeCatalogCategory.TomesAndSpecial => entry.Category is ItemCategory.Quest or ItemCategory.None ||
                                                   (entry.Category == ItemCategory.Consumable && IsScrollOrTome(entry)),
        CreativeCatalogCategory.SurvivalInventory => false,
        _ => true,
    };

    private static bool IsScrollOrTome(ItemCatalogEntry entry) =>
        entry.Code.Contains("scroll", StringComparison.OrdinalIgnoreCase) ||
        entry.Code.Contains("tome", StringComparison.OrdinalIgnoreCase);
}
