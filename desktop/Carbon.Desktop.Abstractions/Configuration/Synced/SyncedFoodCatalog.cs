// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using System.Text.Json;
using Carbon.Configuration.Catalog;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Items.Definitions;
using Carbon.Survival.Config;
using Carbon.Survival.Food;

namespace Carbon.Desktop.Abstractions.Configuration.Synced;

/// <summary>
/// The client's view of the server's <c>food.json</c> (ADR-014, ADR-016), used for HUD tooltips (nutrition and spoil
/// time). Replaced whole each time a sync completes; readers on any thread see either the old or the new catalog.
/// </summary>
public sealed class SyncedFoodCatalog
{
    /// <summary>Name of the synced food document.</summary>
    public const string DocumentName = "food";

    /// <summary>Name of the synced needs document (supplies the food capacity used for validation).</summary>
    public const string NeedsDocumentName = "needs";

    private volatile FoodCatalog? _current;
    private volatile NeedsConfig _needs = new();

    /// <summary>Gets the catalog from the last verified sync, or <see langword="null"/> before the first one.</summary>
    public FoodCatalog? Current => _current;

    /// <summary>Gets the food fraction from which the server refuses a meal (<c>fullThreshold</c> of <c>needs.json</c>).</summary>
    public float FullThreshold => _needs.FullThreshold;

    /// <summary>Gets the needs tuning of the last verified sync (built-in values before the first one).</summary>
    public NeedsConfig Needs => _needs;

    /// <summary>Rebuilds the catalog from a verified config sync.</summary>
    /// <param name="config">Verified server config.</param>
    /// <returns><see langword="true"/> when <c>food.json</c> was present and valid; otherwise the previous catalog stays.</returns>
    public bool Apply(ConfigCatalog config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (!config.TryGet(DocumentName, out ConfigCatalogEntry? food))
        {
            return false;
        }

        try
        {
            NeedsConfig tuning = config.TryGet(NeedsDocumentName, out ConfigCatalogEntry? needs)
                ? NeedsConfig.LoadFromJson(Encoding.UTF8.GetString(needs.Utf8.Span))
                : new NeedsConfig();
            _current = FoodCatalog.LoadFromJson(Encoding.UTF8.GetString(food.Utf8.Span), tuning.FoodMax);
            _needs = tuning;
            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException)
        {
            return false;
        }
    }

    /// <summary>Looks up the food definition of an item id via the synced item catalog.</summary>
    /// <param name="items">The session's synced item catalog (resolves the item's code).</param>
    /// <param name="itemId">Item id.</param>
    /// <param name="food">The food definition when the item is edible.</param>
    /// <returns><see langword="true"/> when the item is a food in <c>food.json</c>.</returns>
    public bool TryGet(SyncedItemCatalog items, uint itemId, [MaybeNullWhen(false)] out FoodDefinition food)
    {
        ArgumentNullException.ThrowIfNull(items);
        FoodCatalog? catalog = _current;
        if (catalog is not null &&
            items.TryGet(itemId, out ItemCatalogEntry? item) &&
            catalog.TryGetIndex(item.Code, out int index))
        {
            food = catalog.Get(index);
            return true;
        }

        food = null;
        return false;
    }

    /// <summary>
    /// Formats the tooltip line for a food stack, e.g. <c>"+25 food  Spoils in 12m"</c> or <c>"+40 food"</c>.
    /// </summary>
    /// <param name="food">Food definition.</param>
    /// <param name="freshnessSeconds">The stack's remaining freshness (0 = not perishable or not stamped yet).</param>
    /// <returns>The tooltip line.</returns>
    public static string FormatTooltip(FoodDefinition food, float freshnessSeconds)
    {
        ArgumentNullException.ThrowIfNull(food);

        int nutrition = (int)MathF.Round(food.Nutrition);
        if (!food.IsPerishable)
        {
            return GameText.Format("food.tooltip", new TextArg("nutrition", nutrition));
        }

        float seconds = freshnessSeconds > 0f ? freshnessSeconds : food.SpoilSeconds;
        return GameText.Format("food.tooltip_perishable", new TextArg("nutrition", nutrition), new TextArg("time", FormatDuration(seconds)));
    }

    /// <summary>Formats a duration in up to two units, as <c>"1h 5m"</c>, <c>"11m 30s"</c> or <c>"45s"</c> in English.</summary>
    /// <param name="seconds">Duration in seconds.</param>
    /// <returns>The formatted duration.</returns>
    public static string FormatDuration(float seconds) => DurationTextFormatter.Format(seconds);
}
