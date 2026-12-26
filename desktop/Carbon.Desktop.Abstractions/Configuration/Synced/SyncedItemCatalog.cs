// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Text;
using Carbon.Configuration.Catalog;
using Carbon.Economy.Config;
using Carbon.Economy.Vendor;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Sets;
using Carbon.Items.Sockets;
using Carbon.Items.Catalog;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.LuckyWheel;
using Carbon.Items.Repair;

namespace Carbon.Desktop.Abstractions.Configuration.Synced;

/// <summary>
/// One session's view of the server's <c>items.json</c>, <c>recipes.json</c> and <c>enhancement.json</c> (ADR-014, ADR-024): item names, stats, stack sizes,
/// durability and recipes come from the synced documents, never from tables compiled into the client, so items and recipes
/// the server adds show up without a client build. The HUD, crafting window and client prediction read
/// <see cref="Rules"/>. Owned by the session (<see cref="World.IWorldInventoryView.Items"/>); each verified sync replaces the
/// rules whole, so readers on any thread see either the old or the new set.
/// </summary>
public sealed class SyncedItemCatalog
{
    /// <summary>Name of the synced document.</summary>
    public const string DocumentName = "items";

    /// <summary>Name of the synced recipe document.</summary>
    public const string RecipesDocumentName = "recipes";

    /// <summary>Name of the synced forge enhancement document (ADR-024).</summary>
    public const string EnhancementDocumentName = "enhancement";

    /// <summary>Name of the synced repair document (ADR-028).</summary>
    public const string RepairDocumentName = "repair";

    /// <summary>Config document name of the enchant pool (ADR-052).</summary>
    public const string EnchantmentsDocumentName = "enchantments";

    /// <summary>Config document name of the Lucky Wheel prize pool (ADR-082).</summary>
    public const string LuckyWheelDocumentName = "lucky_wheel";

    /// <summary>Config document name of the armor sets (ADR-087).</summary>
    public const string ItemSetsDocumentName = "item_sets";

    /// <summary>Config document name of the sockets and gems (ADR-093).</summary>
    public const string GemsDocumentName = "gems";

    private volatile CraftingFeeConfig? _craftingFees;
    private readonly Lazy<ItemRules> _fallback = new(ItemRules.LoadShippedDefaults);
    private volatile ItemRules? _synced;

    /// <summary>Gets the item catalog from the last verified sync, or <see langword="null"/> before the first one.</summary>
    public ItemCatalog? Current => _synced?.ItemCatalog;

    /// <summary>
    /// Gets the rules from the last verified sync. Before the first sync (title and character screens) this is the
    /// copy of the shipped tables built into <c>Carbon.Items</c>.
    /// </summary>
    public ItemRules Rules => _synced ?? _fallback.Value;

    /// <summary>Rebuilds the rules from a verified config sync.</summary>
    /// <param name="config">Verified server config.</param>
    /// <returns><see langword="true"/> when <c>items.json</c>, <c>recipes.json</c>, <c>enhancement.json</c>, <c>repair.json</c> were present and valid (and <c>enchantments.json</c>, <c>lucky_wheel.json</c> and <c>item_sets.json</c> and <c>gems.json</c>, when sent, are valid); otherwise the previous rules stay.</returns>
    public bool Apply(ConfigCatalog config)
    {
        ArgumentNullException.ThrowIfNull(config);

        // Recipe ids must match the server's, so a sync without a valid recipes.json is rejected as a whole.
        if (!config.TryGet(DocumentName, out ConfigCatalogEntry? entry)
            || !config.TryGet(RecipesDocumentName, out ConfigCatalogEntry? recipesEntry)
            || !config.TryGet(EnhancementDocumentName, out ConfigCatalogEntry? enhancementEntry)
            || !config.TryGet(RepairDocumentName, out ConfigCatalogEntry? repairEntry))
        {
            return false;
        }

        try
        {
            ItemCatalog items = ItemCatalog.LoadFromJson(Encoding.UTF8.GetString(entry.Utf8.Span));
            RecipeCatalog recipes = RecipeCatalog.LoadFromJson(Encoding.UTF8.GetString(recipesEntry.Utf8.Span), items);
            EnhancementTable enhancement = EnhancementTable.LoadFromJson(Encoding.UTF8.GetString(enhancementEntry.Utf8.Span), items);
            RepairTable repair = RepairTable.LoadFromJson(Encoding.UTF8.GetString(repairEntry.Utf8.Span), items, enhancement);
            // enchantments.json (ADR-052) and lucky_wheel.json (ADR-082) are optional in a sync: without them the shipped copy is used.
            string enchantmentsJson = config.TryGet(EnchantmentsDocumentName, out ConfigCatalogEntry? enchantmentsEntry)
                ? Encoding.UTF8.GetString(enchantmentsEntry.Utf8.Span)
                : ItemRules.ReadShippedDocument("enchantments.json");
            EnchantmentCatalog enchantments = EnchantmentCompiler.LoadFromJson(enchantmentsJson, items);
            string luckyWheelJson = config.TryGet(LuckyWheelDocumentName, out ConfigCatalogEntry? luckyWheelEntry)
                ? Encoding.UTF8.GetString(luckyWheelEntry.Utf8.Span)
                : ItemRules.ReadShippedDocument("lucky_wheel.json");
            LuckyWheelTable luckyWheel = LuckyWheelTable.LoadFromJson(luckyWheelJson, items);
            string itemSetsJson = config.TryGet(ItemSetsDocumentName, out ConfigCatalogEntry? itemSetsEntry)
                ? Encoding.UTF8.GetString(itemSetsEntry.Utf8.Span)
                : ItemRules.ReadShippedDocument("item_sets.json");
            ItemSetCatalog itemSets = ItemSetCatalog.LoadFromJson(itemSetsJson, items);
            string gemsJson = config.TryGet(GemsDocumentName, out ConfigCatalogEntry? gemsEntry)
                ? Encoding.UTF8.GetString(gemsEntry.Utf8.Span)
                : ItemRules.ReadShippedDocument("gems.json");
            GemCatalog gems = GemCatalog.LoadFromJson(gemsJson, items);
            // Fees are only shown (ADR-115); without a document the client shows none and the server still charges its own.
            _craftingFees = config.TryGet(CraftingFeeConfig.DocumentName, out ConfigCatalogEntry? feesEntry)
                ? CraftingFeeConfig.LoadFromJson(Encoding.UTF8.GetString(feesEntry.Utf8.Span))
                : null;
            _synced = new ItemRules(items, recipes, enhancement, repair, enchantments, luckyWheel, itemSets, gems);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>Gets the gold the server charges to craft <paramref name="recipe"/> once, by the server's own rule (ADR-115).</summary>
    /// <param name="recipe">Recipe.</param>
    /// <param name="fee">The fee when known.</param>
    /// <returns><see langword="true"/> once the server's fee and item documents have synced.</returns>
    public bool TryGetCraftingFee(CraftingRecipe recipe, out long fee)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        CraftingFeeConfig? fees = _craftingFees;
        ItemRules? rules = _synced;
        fee = fees is null || rules is null ? 0 : CraftingFeeRule.GetFee(recipe, rules.ItemCatalog, fees);
        return fees is not null && rules is not null;
    }

    /// <summary>Looks up an item definition.</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="item">The definition when known.</param>
    /// <returns><see langword="true"/> when the server's catalog defines <paramref name="itemId"/>.</returns>
    public bool TryGet(uint itemId, [MaybeNullWhen(false)] out ItemCatalogEntry item)
    {
        ItemRules? rules = _synced;
        if (rules is not null)
        {
            return rules.ItemCatalog.TryGet(itemId, out item);
        }

        item = null;
        return false;
    }

    /// <summary>
    /// Returns the localized display name of an item (<c>item.&lt;code&gt;.name</c>, falling back to the config name; ADR-023),
    /// the localized "empty" label for id 0, or a localized "unknown item" label when the catalog lacks the id.
    /// </summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>The display name.</returns>
    public string GetDisplayName(uint itemId)
    {
        if (itemId == 0U)
        {
            return GameText.Get("item.empty");
        }

        return this.TryGet(itemId, out ItemCatalogEntry? item) && item.Name.Length > 0
            ? (item.Code.Length > 0 ? GameText.ItemName(item.Code, item.Name) : item.Name)
            : GameText.Format("item.unknown", TextArg.Ungrouped("id", itemId));
    }

    /// <summary>Returns the maximum stack size of an item (1 when unknown).</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>The maximum stack size.</returns>
    public int GetMaxStackSize(uint itemId) =>
        this.TryGet(itemId, out ItemCatalogEntry? item) ? Math.Max(1, item.MaxStack) : 1;
}
