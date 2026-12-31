// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>
/// What the enchantment draws pick from fixed seeds, on a pool of the test's own. Each result also holds the next
/// number of the stream: a draw that takes more or fewer numbers changes the record.
/// </summary>
public sealed class PickRecordTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly EnchantmentCatalog s_catalog = EnchantmentCompiler.LoadFromJson(TestEnchantments.Json, s_rules.ItemCatalog);

    [Fact]
    public void TryRollLine_FixedSeeds_PicksAsRecorded()
    {
        ItemArchetype[] items = [Item("iron_sword"), Item("iron_chestplate"), Item("slime_ring")];

        string digest = PickRecord.Of(seed =>
        {
            DeterministicRandom random = new(seed);
            ItemArchetype item = items[(int)(seed % 3)];
            ItemEnchantments lines = ItemEnchantments.None;
            string result = string.Empty;
            for (int i = 0; i < 3 && EnchantPool.TryRollLine(s_catalog, item, 3, in lines, s_catalog.Scrolls.RerollWeights, ref random, out EnchantLine line); i++)
            {
                lines.TryAppend(line, out lines).Should().BeTrue();
                result += $"{line.EnchantId}.{line.Rank};";
            }

            return $"{result}{random.NextULong()}";
        });

        digest.Should().Be("ED356A9FD83A1252B299C021B676347190806F50C44939256FA24C187354E00E");
    }

    [Fact]
    public void RollRank_FixedSeeds_PicksAsRecorded()
    {
        s_catalog.TryGet(1, out EnchantDefinition def).Should().BeTrue();

        string digest = PickRecord.Of(seed =>
        {
            DeterministicRandom random = new(seed);
            byte rank = EnchantPool.RollRank(def, [40, 30, 15, 10, 5], budgetRoom: (seed % 8) + 1f, ref random);
            return $"{rank};{random.NextULong()}";
        });

        digest.Should().Be("68631966C3F499F3B102B8F407AEDD005342C50CCA01CC1D14E3624055005CAA");
    }

    private static ItemArchetype Item(string code)
    {
        s_rules.ItemCatalog.TryGetByCode(code, out ItemCatalogEntry? entry).Should().BeTrue();
        s_rules.Items.TryGet(entry!.Id, out ItemArchetype? item).Should().BeTrue();
        return item!;
    }
}
