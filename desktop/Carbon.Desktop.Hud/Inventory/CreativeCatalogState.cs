// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Social;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Hud.Inventory;

/// <summary>
/// Holds search text, active category tab, scroll row, and Creative cursor pickup state with cached filtered
/// catalog results rebuilt only when inputs or locale change (zero per-frame heap allocation, ADR-078).
/// </summary>
internal sealed class CreativeCatalogState
{
    internal const int GridColumns = 7;
    internal const int GridRows = 6;
    internal const int VisibleSlots = GridColumns * GridRows;

    private readonly List<ItemCatalogEntry> _filtered = new(128);
    private ItemCatalog? _cachedCatalog;
    private CreativeCatalogCategory _cachedCategory = (CreativeCatalogCategory)255;
    private string _cachedQuery = string.Empty;
    private int _cachedLocaleVersion = -1;

    /// <summary>Gets the Vietnamese-capable search input box for filtering items.</summary>
    public SocialTextInput SearchInput { get; } = new(maxLength: 36);

    /// <summary>Gets or sets the active category tab.</summary>
    public CreativeCatalogCategory ActiveCategory { get; set; } = CreativeCatalogCategory.All;

    /// <summary>Gets or sets the top visible grid row index.</summary>
    public int ScrollRow { get; set; }

    /// <summary>Gets or sets whether the right-hand Creative Catalog pane is collapsed.</summary>
    public bool IsCollapsed { get; set; }

    /// <summary>Gets or sets the catalog item currently held on the cursor (<c>0</c> = none).</summary>
    public ushort CarriedItemId { get; set; }

    /// <summary>Gets or sets the stack count held on the Creative cursor.</summary>
    public ushort CarriedQuantity { get; set; }

    /// <summary>Gets the total number of rows in the current filtered result.</summary>
    public int TotalRows => (_filtered.Count + GridColumns - 1) / GridColumns;

    /// <summary>Gets the maximum valid <see cref="ScrollRow"/> for the current filtered result.</summary>
    public int MaxScrollRow => Math.Max(0, this.TotalRows - GridRows);

    /// <summary>Clears any Creative cursor item without sending a drop.</summary>
    public void ClearCarried()
    {
        this.CarriedItemId = 0;
        this.CarriedQuantity = 0;
    }

    /// <summary>Clamps <see cref="ScrollRow"/> within valid bounds.</summary>
    public void ScrollBy(int deltaRows) =>
        this.ScrollRow = Math.Clamp(this.ScrollRow + deltaRows, 0, this.MaxScrollRow);

    /// <summary>Returns the cached filtered catalog items, rebuilding only when catalog, category, query, or locale changes.</summary>
    public IReadOnlyList<ItemCatalogEntry> GetFilteredItems(ItemCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        int localeVersion = GameText.Current.Version;
        string query = this.SearchInput.Text.Trim();
        if (ReferenceEquals(_cachedCatalog, catalog) &&
            _cachedCategory == this.ActiveCategory &&
            string.Equals(_cachedQuery, query, StringComparison.Ordinal) &&
            _cachedLocaleVersion == localeVersion)
        {
            return _filtered;
        }

        _cachedCatalog = catalog;
        _cachedCategory = this.ActiveCategory;
        _cachedQuery = query;
        _cachedLocaleVersion = localeVersion;
        _filtered.Clear();

        ReadOnlySpan<ItemCatalogEntry> all = catalog.All;
        for (int i = 0; i < all.Length; i++)
        {
            ItemCatalogEntry entry = all[i];
            if (!MatchesCategory(entry.Category, this.ActiveCategory))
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

        this.ScrollRow = Math.Clamp(this.ScrollRow, 0, this.MaxScrollRow);
        return _filtered;
    }

    private static bool MatchesCategory(ItemCategory itemCategory, CreativeCatalogCategory tab) => tab switch
    {
        CreativeCatalogCategory.All => true,
        CreativeCatalogCategory.WeaponsAndTools => itemCategory is ItemCategory.Weapon or ItemCategory.Tool,
        CreativeCatalogCategory.ArmorAndAccessories => itemCategory is ItemCategory.Armor or ItemCategory.Accessory,
        CreativeCatalogCategory.BuildingAndStations => itemCategory == ItemCategory.Placeable,
        CreativeCatalogCategory.MaterialsAndOres => itemCategory == ItemCategory.Resource,
        CreativeCatalogCategory.FoodAndAlchemy => itemCategory == ItemCategory.Consumable,
        CreativeCatalogCategory.TomesAndSpecial => itemCategory is ItemCategory.Quest or ItemCategory.None,
        _ => true,
    };
}
