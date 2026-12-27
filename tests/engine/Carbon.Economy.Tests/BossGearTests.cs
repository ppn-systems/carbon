// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Contracts.Items.Inventory;
using Carbon.Economy.Loot;
using Carbon.Economy.WorldBoss;
using Carbon.Items.Crafting;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>Every boss has one signature item: a 2 % drop, 1 % from the world boss, or ten of its trophies (prompt 127).</summary>
public sealed class BossGearTests
{
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "config"));

    public static TheoryData<string, string, int, string> Bosses => new()
    {
        { "gnoll_warchief", "warchief_fang_talisman", 4, "warchief_banner" },
        { "tidecaller_hydra", "hydra_scale_pendant", 4, "hydra_fang" },
        { "sun_scarab_pharaoh", "sun_scarab_brooch", 4, "pharaoh_ankh" },
        { "elder_rootwarden", "rootwarden_seed_charm", 5, "rootwarden_heart" },
        { "mire_matriarch", "matriarch_venom_locket", 5, "matriarch_gland" },
        { "glacial_titan", "titan_frost_signet", 5, "frost_heart" },
        { "boss_crypt_warden", "warden_grave_axe", 5, "warden_sigil" },
        { "crimson_overlord", "overlord_bloodblade", 6, "overlord_horn" },
        { "tempest_roc", "roc_galeforce_bow", 6, "tempest_plume" },
        { "leviathan", "leviathan_tide_staff", 6, "leviathan_scale" },
    };

    [Theory]
    [MemberData(nameof(Bosses))]
    public void Boss_DropsItsPieceAtTwoPercent_AndItIsCraftedFromTenTrophies(string table, string piece, int tier, string trophy)
    {
        s_economy.Loot.TryGet(table, out LootTable? loot).Should().BeTrue();
        ItemCatalogEntry item = Item(piece);

        loot!.SignatureItemId.Should().Be(item.Id);
        loot.SignatureChancePpm.Should().Be(20_000);
        item.Tier.Should().Be(tier);
        item.VendorBuyable.Should().BeFalse();
        loot.Weighted.ToArray().Should().ContainSingle(e => e.ItemId == Item(trophy).Id)
            .Which.Weight.Should().Be(10, "every trophy drops at the same weight");
        loot.Weighted.ToArray().Should().NotContain(e => e.ItemId == item.Id, "the piece has its own chance");

        CraftingRecipe recipe = Recipe(item.Id);
        recipe.Ingredients.Should().Contain(i => i.ItemId == Item(trophy).Id && i.Quantity == 10);
        recipe.Ingredients.Should().HaveCountGreaterThan(1, "materials of the tier are spent too");
    }

    [Fact]
    public void Pieces_AreSixAccessoriesAndFourWeapons()
    {
        ItemCatalogEntry[] pieces = [.. Pieces()];

        pieces.Should().HaveCount(10).And.OnlyHaveUniqueItems(p => p.Id);
        pieces.Count(p => p.Category == ItemCategory.Accessory).Should().Be(6);
        ItemCatalogEntry[] weapons = [.. pieces.Where(p => p.Category == ItemCategory.Weapon)];
        weapons.Should().HaveCount(4);
        weapons.Count(w => w.Capabilities == ToolCapabilities.MeleeWeapon).Should().Be(2, "a sword and an axe");
        weapons.Should().ContainSingle(w => w.Capabilities == ToolCapabilities.RangedBow);
        weapons.Should().ContainSingle(w => w.Capabilities == ToolCapabilities.MagicFocus);
    }

    [Fact]
    public void Accessories_StayWithinFivePercentOfTheBestCrafted_AndLeanOnAStatItLacks()
    {
        foreach (ItemCatalogEntry piece in Pieces().Where(p => p.Category == ItemCategory.Accessory))
        {
            ItemCatalogEntry best = Crafted(piece).MaxBy(Budget)!;

            Budget(piece).Should().BeLessThanOrEqualTo(Budget(best) * 1.05, "{0} against {1}", piece.Code, best.Code);
            (piece.CritChance + piece.AttackSpeedBonus).Should().Be(0f, "an accessory gives only defence, health and mana");
            ((best.ArmorDefense == 0f && piece.ArmorDefense > 0f) ||
                (best.BonusHealth == 0f && piece.BonusHealth > 0f) ||
                (best.BonusMana == 0f && piece.BonusMana > 0f)).Should().BeTrue("{0} has a stat {1} lacks", piece.Code, best.Code);
        }
    }

    [Fact]
    public void Weapons_LeanOnAttackSpeed_WhichNoCraftedOneOfTheTierHas()
    {
        foreach (ItemCatalogEntry piece in Pieces().Where(p => p.Category == ItemCategory.Weapon))
        {
            piece.AttackSpeedBonus.Should().BePositive(piece.Code);
            Crafted(piece).Should().NotBeEmpty().And.OnlyContain(c => c.AttackSpeedBonus == 0f);
        }
    }

    [Fact]
    public void WorldBoss_RollsTheSpeciesPieceAtOnePercent()
    {
        WorldBossTable table = s_economy.WorldBoss!;
        DeterministicRandom random = new(127UL);
        const int Rolls = 100_000;

        table.Settings.SignatureChance.Should().Be(0.01f);
        for (int species = 0; species < table.Settings.Species.Count; species++)
        {
            s_economy.Loot.TryGet(table.Settings.Species[species].Monster, out LootTable? loot).Should().BeTrue();
            table.Settings.Species[species].Signature.Should().Be(Code(loot!.SignatureItemId), "the world boss gives the lair boss's piece");
        }

        int got = 0;
        for (int i = 0; i < Rolls; i++)
        {
            WorldBossReward reward = table.Roll(table.Settings.Species[1].Monster, 100, 1_000d, s_economy.Prices, ref random);
            got += reward.SignatureId == 0U ? 0 : 1;
            reward.SignatureId.Should().BeOneOf(0U, Item(table.Settings.Species[1].Signature).Id);
        }

        got.Should().BeInRange(Rolls * 85 / 10_000, Rolls * 115 / 10_000);
    }

    [Fact]
    public void Roll_SignaturePiece_ComesAtItsChance_OncePerKill_AndChangesNoOtherDraw()
    {
        s_economy.Loot.TryGet("gnoll_warchief", out LootTable? with).Should().BeTrue();
        LootTable certain = Compile(chancePpm: 1_000_000);
        LootTable without = Compile(chancePpm: null);
        uint piece = Item("warchief_fang_talisman").Id;
        LootContext kill = new(50, 50, IsBoss: true);
        LootContext bonus = kill with { IsBonusRoll = true };

        const int Kills = 20_000;
        int got = 0;
        for (int i = 0; i < Kills; i++)
        {
            got += Quantity(with!, kill, (ulong)i, piece);
            Quantity(certain, kill, (ulong)i, piece).Should().Be(1);
            Quantity(certain, bonus, (ulong)i, piece).Should().Be(0, "a bonus roll of the same kill gives no second chance");
        }

        got.Should().BeInRange(Kills * 17 / 1000, Kills * 23 / 1000);

        Span<LootDrop> a = stackalloc LootDrop[16];
        Span<LootDrop> b = stackalloc LootDrop[16];
        DeterministicRandom first = new(5UL);
        DeterministicRandom second = new(5UL);
        LootPityState pityA = default;
        LootPityState pityB = default;
        LootRollOutcome x = LootRoller.Roll(certain, kill, ref first, ref pityA, a);
        LootRollOutcome y = LootRoller.Roll(without, kill, ref second, ref pityB, b);
        a[..(x.ItemCount - 1)].ToArray().Should().Equal(b[..y.ItemCount].ToArray());
        (x.Gold, x.Diamonds).Should().Be((y.Gold, y.Diamonds));
    }

    [Theory]
    [InlineData(false, 100)]
    [InlineData(true, 0)]
    [InlineData(true, 1_000_001)]
    public void Load_SignatureOutsideItsRules_IsRejected(bool boss, int chancePpm)
    {
        Action load = () => Compile(chancePpm, boss);

        load.Should().Throw<InvalidDataException>();
    }

    private static LootTable Compile(int? chancePpm, bool boss = true)
    {
        LootTableDefinition definition = new()
        {
            Id = "test",
            Boss = boss,
            MaxLevel = 99,
            GoldBase = 5,
            Rolls = 3,
            Signature = chancePpm is { } ppm ? new LootSignatureDefinition { Item = "warchief_fang_talisman", ChancePpm = ppm } : null,
            Entries = [new LootEntryDefinition { Item = "gnoll_hide", Weight = 1, Min = 1, Max = 3, MinLevel = 1 }],
        };
        LootCatalog catalog = LootCatalog.Compile([definition], s_economy.Items, s_economy.Config);
        catalog.TryGet("test", out LootTable? table).Should().BeTrue();
        return table!;
    }

    private static int Quantity(LootTable table, in LootContext context, ulong seed, uint itemId)
    {
        Span<LootDrop> drops = stackalloc LootDrop[16];
        DeterministicRandom random = new(seed + 1UL);
        LootPityState pity = default;
        LootRollOutcome outcome = LootRoller.Roll(table, context, ref random, ref pity, drops);
        int quantity = 0;
        foreach (LootDrop drop in drops[..outcome.ItemCount])
        {
            quantity += drop.ItemId == itemId ? drop.Quantity : 0;
        }

        return quantity;
    }

    private static IEnumerable<ItemCatalogEntry> Pieces() => Bosses.Select(row => Item((string)row[1]));

    // The other craftable items of the same tier and kind.
    private static List<ItemCatalogEntry> Crafted(ItemCatalogEntry piece)
    {
        HashSet<uint> pieces = [.. Pieces().Select(p => p.Id)];
        List<ItemCatalogEntry> crafted = [];
        foreach (CraftingRecipe recipe in s_economy.Recipes.All)
        {
            if (!pieces.Contains(recipe.Output.ItemId) && s_economy.Items.TryGet(recipe.Output.ItemId, out ItemCatalogEntry? item) &&
                item.Category == piece.Category && item.Tier == piece.Tier &&
                (piece.Category != ItemCategory.Weapon || item.Capabilities == piece.Capabilities))
            {
                crafted.Add(item);
            }
        }

        return crafted;
    }

    private static double Budget(ItemCatalogEntry item) => (2d * item.ArmorDefense) + (0.5d * (item.BonusHealth + item.BonusMana));

    private static CraftingRecipe Recipe(uint output)
    {
        List<CraftingRecipe> found = [];
        foreach (CraftingRecipe recipe in s_economy.Recipes.All)
        {
            if (recipe.Output.ItemId == output)
            {
                found.Add(recipe);
            }
        }

        return found.Should().ContainSingle().Which;
    }

    private static ItemCatalogEntry Item(string code)
    {
        s_economy.Items.TryGetByCode(code, out ItemCatalogEntry? item).Should().BeTrue(code);
        return item!;
    }

    private static string Code(uint id)
    {
        s_economy.Items.TryGet(id, out ItemCatalogEntry? item).Should().BeTrue();
        return item!.Code;
    }
}
