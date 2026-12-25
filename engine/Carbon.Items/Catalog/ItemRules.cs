// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Data.Registry;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Items.LuckyWheel;
using Carbon.Items.Repair;
using Carbon.Items.Sets;
using Carbon.Items.Sockets;

namespace Carbon.Items.Catalog;

/// <summary>
/// One immutable snapshot of the data-driven item and recipe tables (<c>items.json</c>, <c>recipes.json</c>) and the
/// stat lookups built on them. Owners hold an instance and pass it to the item policies: the server builds it from its
/// loaded config (one per <c>GameEconomy</c>, swapped whole on hot reload) and the desktop from each verified config
/// sync. There is no process-wide installed table, so several worlds or tests can run different configs side by side.
/// </summary>
public sealed class ItemRules
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ItemRules"/> class.
    /// </summary>
    /// <param name="items">Validated item catalog.</param>
    /// <param name="recipes">Recipe catalog compiled against <paramref name="items"/>.</param>
    /// <param name="enhancement">Forge enhancement table compiled against <paramref name="items"/> (<c>enhancement.json</c>).</param>
    /// <param name="repair">Repair table compiled against <paramref name="items"/> (<c>repair.json</c>, ADR-028).</param>
    /// <param name="enchantments">Enchant pool compiled against <paramref name="items"/> (<c>enchantments.json</c>, ADR-052), or <see langword="null"/> for none.</param>
    /// <param name="luckyWheel">Lucky Wheel prize table compiled against <paramref name="items"/> (<c>lucky_wheel.json</c>, ADR-082), or <see langword="null"/> for none.</param>
    /// <param name="itemSets">Armor sets compiled against <paramref name="items"/> (<c>item_sets.json</c>, ADR-087), or <see langword="null"/> for none.</param>
    /// <param name="gems">Sockets and gems compiled against <paramref name="items"/> (<c>gems.json</c>, ADR-093), or <see langword="null"/> for none.</param>
    public ItemRules(
        ItemCatalog items,
        RecipeCatalog recipes,
        EnhancementTable enhancement,
        RepairTable repair,
        EnchantmentCatalog? enchantments = null,
        LuckyWheelTable? luckyWheel = null,
        ItemSetCatalog? itemSets = null,
        GemCatalog? gems = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(recipes);
        ArgumentNullException.ThrowIfNull(enhancement);
        ArgumentNullException.ThrowIfNull(repair);
        this.ItemCatalog = items;
        this.RecipeCatalog = recipes;
        this.Enhancement = enhancement;
        this.Repair = repair;
        this.Enchantments = enchantments ?? EnchantmentCatalog.Empty;
        this.LuckyWheel = luckyWheel ?? LuckyWheelTable.Empty;
        this.ItemSets = itemSets ?? ItemSetCatalog.Empty;
        this.Gems = gems ?? GemCatalog.Empty;
        this.Items = items.BuildArchetypeRegistry();
    }

    /// <summary>Gets the item catalog (codes, prices, rarity).</summary>
    public ItemCatalog ItemCatalog { get; }

    /// <summary>Gets the recipe catalog.</summary>
    public RecipeCatalog RecipeCatalog { get; }

    /// <summary>Gets the forge enhancement table (outcome weights, materials, gold fees, protection scrolls).</summary>
    public EnhancementTable Enhancement { get; }

    /// <summary>Gets the repair table (material families, station tiers, blacksmith fee; ADR-028).</summary>
    public RepairTable Repair { get; }

    /// <summary>Gets the enchant pool, scroll grades, budgets and cost curve (ADR-052).</summary>
    public EnchantmentCatalog Enchantments { get; }

    /// <summary>Gets the Lucky Wheel prize pool and ticket spin costs (ADR-082).</summary>
    public LuckyWheelTable LuckyWheel { get; }

    /// <summary>Gets the armor sets and their bonuses (ADR-087).</summary>
    public ItemSetCatalog ItemSets { get; }

    /// <summary>Gets the sockets and gems (ADR-093).</summary>
    public GemCatalog Gems { get; }

    /// <summary>Gets the item archetypes (combat, tool, armor and consumable stats).</summary>
    public DefinitionRegistry<uint, ItemArchetype> Items { get; }

    /// <summary>Gets the compiled crafting recipes.</summary>
    public DefinitionRegistry<uint, CraftingRecipe> Recipes => this.RecipeCatalog.Registry;

    /// <summary>
    /// Builds rules from the copy of the shipped <c>resources/config</c> embedded at build time. For tests, offline
    /// tools and worlds started without a config directory; a running server or synced client uses its own config.
    /// </summary>
    /// <returns>A new instance.</returns>
    public static ItemRules LoadShippedDefaults()
    {
        ItemCatalog items = ItemCatalog.LoadFromJson(ReadEmbedded("items.json"));
        EnhancementTable enhancement = EnhancementTable.LoadFromJson(ReadEmbedded("enhancement.json"), items);
        return new ItemRules(
            items,
            RecipeCatalog.LoadFromJson(ReadEmbedded("recipes.json"), items),
            enhancement,
            RepairTable.LoadFromJson(ReadEmbedded("repair.json"), items, enhancement),
            EnchantmentCatalog.LoadFromJson(ReadEmbedded("enchantments.json"), items),
            LuckyWheelTable.LoadFromJson(ReadEmbedded("lucky_wheel.json"), items),
            ItemSetCatalog.LoadFromJson(ReadEmbedded("item_sets.json"), items),
            GemCatalog.LoadFromJson(ReadEmbedded("gems.json"), items));
    }

    /// <summary>Gets the tier (<c>items.json</c> <c>tier</c>, at least 1) of <paramref name="itemId"/>.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>The tier (1 when unknown).</returns>
    public int GetItemTier(uint itemId) =>
        this.ItemCatalog.TryGet(itemId, out ItemCatalogEntry? entry) ? Math.Max(1, entry.Tier) : 1;

    /// <summary>Returns the human-readable HUD display name for an item ID.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>The display name, or <c>"Empty"</c>.</returns>
    public string GetDisplayName(uint itemId) =>
        this.Items.TryGet(itemId, out ItemArchetype? def) && !string.IsNullOrEmpty(def.DisplayName) ? def.DisplayName : "Empty";

    /// <summary>Returns armor defense rating contributed by <paramref name="itemId"/> when equipped.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Defense rating.</returns>
    public float GetArmorDefense(uint itemId) =>
        this.Items.TryGet(itemId, out ItemArchetype? def) ? def.ArmorDefense : 0f;

    /// <summary>Returns bonus max HP contributed by <paramref name="itemId"/> when equipped.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Bonus HP.</returns>
    public float GetArmorBonusHealth(uint itemId) =>
        this.Items.TryGet(itemId, out ItemArchetype? def) ? def.BonusHealth : 0f;

    /// <summary>Returns bonus max Mana contributed by <paramref name="itemId"/> when equipped.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Bonus mana.</returns>
    public float GetArmorBonusMana(uint itemId) =>
        this.Items.TryGet(itemId, out ItemArchetype? def) ? def.BonusMana : 0f;

    /// <summary>Returns baseline melee attack damage for an active item ID.</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Base damage (12 for an empty hand or unknown item).</returns>
    public float GetWeaponBaseDamage(uint itemId) =>
        this.Items.TryGet(itemId, out ItemArchetype? def) ? def.BaseDamage : 12f;

    /// <summary>Returns harvest damage per strike against flora props (trees, bushes, cacti).</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Harvest damage.</returns>
    public float GetFloraHarvestDamage(uint itemId) =>
        this.Items.TryGet(itemId, out ItemArchetype? def) ? def.FloraHarvestDamage : 20f;

    /// <summary>Returns harvest damage per strike against mineral props (boulders, ore veins, crystals).</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Harvest damage.</returns>
    public float GetMineralHarvestDamage(uint itemId) =>
        this.Items.TryGet(itemId, out ItemArchetype? def) ? def.MineralHarvestDamage : 10f;

    /// <summary>Returns the normalized minimum Builder's Hammer tier required for a structure (<c>1</c> when <paramref name="structureToolTier"/> is <c>0</c>).</summary>
    public static byte RequiredBuildToolTier(byte structureToolTier) => structureToolTier < 1 ? (byte)1 : structureToolTier;

    /// <summary>Returns whether <paramref name="itemId"/> is a build tool (a Builder's Hammer).</summary>
    public bool IsBuildTool(uint itemId) =>
        this.Items.TryGet(itemId, out ItemArchetype? def) && def.Category == ItemCategory.Tool &&
        (def.Capabilities & ToolCapabilities.Build) != 0;

    /// <summary>Returns the carried build tool of the highest <c>HarvestTier</c> in bag/hotbar slots (<c>0..35</c>), or <c>0</c> when none is carried.</summary>
    public uint GetBestBuildTool(ReadOnlySpan<ItemSlot> slots)
    {
        uint best = 0;
        byte tier = 0;
        int bagCount = Math.Min(PlayerInventoryLayout.BagLimit, slots.Length);
        for (int i = 0; i < bagCount; i++)
        {
            ItemSlot slot = slots[i];
            if (!slot.IsEmpty && slot.Quantity > 0 && this.IsBuildTool(slot.ItemId) &&
                this.Items.TryGet(slot.ItemId, out ItemArchetype? def) && def.HarvestTier > tier)
            {
                best = slot.ItemId;
                tier = def.HarvestTier;
            }
        }

        return best;
    }

    /// <summary>Returns the <c>HarvestTier</c> of <see cref="GetBestBuildTool"/>, or <c>0</c> when none is carried.</summary>
    public byte GetBestBuildToolTier(ReadOnlySpan<ItemSlot> slots) =>
        this.Items.TryGet(this.GetBestBuildTool(slots), out ItemArchetype? def) ? def.HarvestTier : (byte)0;

    /// <summary>Returns whether <paramref name="slots"/> carries a Builder's Hammer meeting <see cref="RequiredBuildToolTier(byte)"/>.</summary>
    public bool HasBuildToolForTier(ReadOnlySpan<ItemSlot> slots, byte structureToolTier) =>
        this.GetBestBuildToolTier(slots) >= RequiredBuildToolTier(structureToolTier);

    /// <summary>Returns whether the selected slot holds the kit that builds <paramref name="kind"/>.</summary>
    public bool IsKitInHand(ReadOnlySpan<ItemSlot> slots, int selectedSlot, StructureKind kind) =>
        selectedSlot >= 0 && selectedSlot < slots.Length && !slots[selectedSlot].IsEmpty &&
        this.Items.TryGet(slots[selectedSlot].ItemId, out ItemArchetype? held) &&
        held.Category == ItemCategory.Placeable &&
        held.PlaceableStructureType == (byte)kind;

    /// <summary>
    /// Returns whether a structure costs nothing but the kit that builds it, as a festival decoration does: putting such a
    /// kit up asks for no tool.
    /// </summary>
    public bool IsBuiltFromItsKit(StructureKind kind, IReadOnlyList<MaterialCost> cost)
    {
        ArgumentNullException.ThrowIfNull(cost);
        return cost.Count == 1 &&
            this.ItemCatalog.TryGetByCode(cost[0].ItemId, out ItemCatalogEntry? entry) &&
            this.Items.TryGet(entry.Id, out ItemArchetype? kit) &&
            kit.Category == ItemCategory.Placeable &&
            kit.PlaceableStructureType == (byte)kind;
    }

    /// <summary>
    /// Returns whether a player may place a structure: a creative player always, the kit in the hand is its own tool, and
    /// otherwise a carried build tool of <paramref name="structureToolTier"/> is needed.
    /// </summary>
    public bool CanPlaceStructure(ReadOnlySpan<ItemSlot> slots, int selectedSlot, StructureKind kind, byte structureToolTier, bool isCreative) =>
        isCreative || this.IsKitInHand(slots, selectedSlot, kind) || this.HasBuildToolForTier(slots, structureToolTier);

    /// <summary>Returns a new stack of <paramref name="quantity"/> units of an item, at full durability where it wears.</summary>
    /// <param name="itemId">Item id.</param>
    /// <param name="quantity">Units in the stack.</param>
    /// <returns>The stack.</returns>
    public ItemSlot FreshStack(uint itemId, int quantity) =>
        new(itemId, quantity, Durability: this.Items.TryGet(itemId, out ItemArchetype? def) ? def.MaxDurability : 0f);

    /// <summary>Returns an item's max stack size (99 when unknown).</summary>
    /// <param name="itemId">Item id.</param>
    /// <returns>Max stack size.</returns>
    public int GetMaxStackSize(uint itemId) =>
        this.Items.TryGet(itemId, out ItemArchetype? archetype) ? Math.Max(1, archetype.MaxStackSize) : 99;

    /// <summary>Reads the build-time copy of a shipped config document (<c>items.json</c>, <c>recipes.json</c>, <c>enhancement.json</c>, <c>repair.json</c>, <c>enchantments.json</c>).</summary>
    /// <param name="fileName">Document file name.</param>
    /// <returns>The document text.</returns>
    public static string ReadShippedDocument(string fileName) => ReadEmbedded(fileName);

    private static string ReadEmbedded(string fileName)
    {
        string resource = "Carbon.Items.Config." + fileName;
        using Stream stream = typeof(ItemRules).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Embedded default config '{resource}' is missing.");
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }
}
