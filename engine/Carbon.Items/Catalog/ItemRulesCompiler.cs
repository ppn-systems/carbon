// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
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
/// Puts the eight item tables together as one <see cref="ItemRules"/>, from whatever gives the text of a document: the
/// server's config snapshot, a config folder, a client's config sync or the shipped copies.
/// </summary>
public static class ItemRulesCompiler
{
    /// <summary>File name of the item catalog.</summary>
    public const string ItemsFile = "items.json";

    /// <summary>File name of the recipe catalog.</summary>
    public const string RecipesFile = "recipes.json";

    /// <summary>File name of the forge enhancement table (ADR-024).</summary>
    public const string EnhancementFile = "enhancement.json";

    /// <summary>File name of the repair rules (ADR-028).</summary>
    public const string RepairFile = "repair.json";

    /// <summary>File name of the enchant pool (ADR-052).</summary>
    public const string EnchantmentsFile = "enchantments.json";

    /// <summary>File name of the Lucky Wheel prize layout (ADR-082).</summary>
    public const string LuckyWheelFile = "lucky_wheel.json";

    /// <summary>File name of the armor sets (ADR-087).</summary>
    public const string ItemSetsFile = "item_sets.json";

    /// <summary>File name of the socket and gem rules (ADR-093).</summary>
    public const string GemsFile = "gems.json";

    /// <summary>
    /// Compiles the tables. Items, recipes, enhancement and repair must be there; the shipped copy stands in for any of
    /// the other four that is not.
    /// </summary>
    /// <param name="document">Gives the text of a document by its file name, or <see langword="null"/> when there is none.</param>
    /// <returns>The rules.</returns>
    /// <exception cref="InvalidDataException">Thrown when a needed document is missing, or any is malformed or inconsistent.</exception>
    public static ItemRules Compile(Func<string, string?> document)
    {
        ArgumentNullException.ThrowIfNull(document);
        ItemCatalog items = ItemCatalog.LoadFromJson(Require(document, ItemsFile));
        RecipeCatalog recipes = RecipeCatalog.LoadFromJson(Require(document, RecipesFile), items);
        EnhancementTable enhancement = EnhancementCompiler.LoadFromJson(Require(document, EnhancementFile), items);
        return new ItemRules(
            items,
            recipes,
            enhancement,
            RepairCompiler.LoadFromJson(Require(document, RepairFile), items, enhancement),
            EnchantmentCompiler.LoadFromJson(OrShipped(document, EnchantmentsFile), items),
            LuckyWheelTable.LoadFromJson(OrShipped(document, LuckyWheelFile), items),
            ItemSetCatalog.LoadFromJson(OrShipped(document, ItemSetsFile), items),
            GemCatalog.LoadFromJson(OrShipped(document, GemsFile), items));
    }

    /// <summary>Gives the text of a document that must be there.</summary>
    /// <param name="document">Gives the text of a document by its file name, or <see langword="null"/> when there is none.</param>
    /// <param name="fileName">The document.</param>
    /// <returns>The text.</returns>
    /// <exception cref="InvalidDataException">Thrown when there is none.</exception>
    public static string Require(Func<string, string?> document, string fileName)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document(fileName) ?? throw new InvalidDataException($"{fileName} is missing.");
    }

    private static string OrShipped(Func<string, string?> document, string fileName) =>
        document(fileName) ?? ItemRules.ReadShippedDocument(fileName);
}
