// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Items.Sets;

namespace Carbon.Testing;

/// <summary>Item rules for a test that needs less than the program hands in.</summary>
internal static class TestItemRules
{
    /// <summary>Gets <paramref name="rules"/> with every table but the armor sets, of which it has none.</summary>
    public static ItemRules WithoutSets(ItemRules rules) => new(
        rules.ItemCatalog,
        rules.RecipeCatalog,
        rules.Enhancement,
        rules.Repair,
        rules.Enchantments,
        rules.LuckyWheel,
        ItemSetCatalog.LoadFromJson("""{ "version": 1, "sets": [] }""", rules.ItemCatalog),
        rules.Gems);
}
