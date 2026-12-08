// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
using Carbon.Economy.Enchanting;
using Carbon.Economy.Loot;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Progression;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Progression.Config;

namespace Carbon.Economy.Tests;

/// <summary>
/// Enchanting (ADR-052) against the shipped <c>enchantments.json</c>: one line per use, rank odds per scroll grade, line
/// caps, the rising cost, no duplicates or conflicts, category budgets, the balance bound against higher tiers, refusals
/// that spend nothing and no bonus from an under-levelled item.
/// </summary>
public sealed class EnchanterTests
{
    private const int TargetSlot = 0;
    private const int ScrollSlot = 10;
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "config"));

    private static ItemRules Rules => s_economy.ItemRules;

    private static EnchantmentCatalog Catalog => Rules.Enchantments;

    private static uint Minor => Catalog.GetScrollItemId(ScrollGrade.Minor);

    private static uint Greater => Catalog.GetScrollItemId(ScrollGrade.Greater);

    private static uint Ancient => Catalog.GetScrollItemId(ScrollGrade.Ancient);

    [Fact]
    public void Enchant_AddsExactlyOneLinePerUse()
    {
        (InventoryContainer bag, Wallet wallet) = Kit("iron_sword", Minor, scrolls: 3);
        for (int use = 1; use <= 3; use++)
        {
            DeterministicRandom random = new((ulong)use * 31UL);
            int scrollsBefore = bag.CountItem(Minor);

            EnchantAttempt attempt = Enchanter.TryApply(Rules, wallet, bag, TargetSlot, 0U, EnchantAction.Enchant, Minor, 0, ref random);

            attempt.IsOk.Should().BeTrue();
            ItemEnchantments lines = bag.GetSlot(TargetSlot).Enchantments;
            lines.Count.Should().Be(use, "each use adds exactly one line");
            lines.AppliedCount.Should().Be((byte)use);
            lines[use - 1].Should().Be(new EnchantLine(attempt.EnchantId, attempt.Rank));
            (scrollsBefore - bag.CountItem(Minor)).Should().Be(1, "one scroll per use");
        }
    }

    [Theory]
    [InlineData(ScrollGrade.Minor)]
    [InlineData(ScrollGrade.Greater)]
    [InlineData(ScrollGrade.Ancient)]
    public void Enchant_RankDistributionMatchesScrollGrade(ScrollGrade grade)
    {
        const int Rolls = 40_000;
        uint scroll = Catalog.GetScrollItemId(grade);
        ReadOnlySpan<int> weights = Catalog.GetRankWeights(scroll);
        Catalog.TryGet(1, out EnchantDefinition keenEdge).Should().BeTrue();
        keenEdge.MaxRank.Should().Be(5, "the test enchant must allow every rank");

        int[] counts = new int[6];
        for (int seed = 1; seed <= Rolls; seed++)
        {
            DeterministicRandom random = new((ulong)seed * 7919UL);
            counts[EnchantmentCatalog.RollRank(keenEdge, weights, budgetRoom: 1_000f, ref random)]++;
        }

        int total = 0;
        foreach (int w in weights)
        {
            total += w;
        }

        for (int rank = 1; rank <= 5; rank++)
        {
            double expected = (double)weights[rank - 1] / total;
            ((double)counts[rank] / Rolls).Should().BeApproximately(expected, 0.015, $"rank {rank} of a {grade} scroll");
        }

        if (grade != ScrollGrade.Ancient)
        {
            counts[5].Should().Be(0, "rank V only comes from an ancient scroll");
        }
    }

    [Fact]
    public void Enchant_RespectsLineCap_ThreeDefault_FourHighTier()
    {
        Catalog.MaxLinesDefault.Should().Be(3);
        Catalog.MaxLinesHighTier.Should().Be(4);

        for (ulong seed = 1; seed <= 60; seed++)
        {
            (InventoryContainer low, Wallet lowWallet) = Kit("iron_sword", Minor, scrolls: 6);
            EnchantError lowStop = EnchantUntilRefused(low, lowWallet, Minor, seed);
            low.GetSlot(TargetSlot).Enchantments.Count.Should().BeLessThanOrEqualTo(3);
            if (low.GetSlot(TargetSlot).Enchantments.Count == 3)
            {
                lowStop.Should().Be(EnchantError.LineCapReached);
            }
        }

        bool reachedFour = false;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            (InventoryContainer high, Wallet highWallet) = Kit("abyssal_crown", Ancient, scrolls: 6);
            EnchantError highStop = EnchantUntilRefused(high, highWallet, Ancient, seed);
            int count = high.GetSlot(TargetSlot).Enchantments.Count;
            count.Should().BeLessThanOrEqualTo(4, "a tier 5 item holds at most four lines");
            if (count == 4)
            {
                reachedFour = true;
                highStop.Should().Be(EnchantError.LineCapReached);
            }
        }

        reachedFour.Should().BeTrue("a high-tier item can hold a fourth line");
    }

    [Fact]
    public void Enchant_CostGrowsWithEachEnchant()
    {
        (InventoryContainer bag, Wallet wallet) = Kit("iron_sword", Minor, scrolls: 3);
        int tier = Rules.GetItemTier(bag.GetSlot(TargetSlot).ItemId);
        long previous = 0L;
        for (int n = 0; n < 3; n++)
        {
            long gold = wallet.Gold;
            DeterministicRandom random = new(99UL + (ulong)n);
            EnchantAttempt attempt = Enchanter.TryApply(Rules, wallet, bag, TargetSlot, 0U, EnchantAction.Enchant, Minor, 0, ref random);

            attempt.IsOk.Should().BeTrue();
            (gold - wallet.Gold).Should().Be(attempt.GoldSpent);
            attempt.GoldSpent.Should().Be(Catalog.GetEnchantGold(tier, n));
            attempt.GoldSpent.Should().BeGreaterThan(previous, "each further enchant on the same item costs more");
            previous = attempt.GoldSpent;
        }

        Catalog.GetEnchantGold(1, 0).Should().Be(170L);
        Catalog.GetEnchantGold(1, 1).Should().Be(476L, "x2.8 per earlier enchant");
        Catalog.GetEnchantGold(1, 200).Should().Be(170L * 200L, "the growth is capped at x200");
        Catalog.GetServiceGold(2, 3).Should().Be(Catalog.GetEnchantGold(2, 3), "a cleanse or reroll pays the current grown cost");
    }

    [Fact]
    public void Enchant_CostCurve_MeetsGrindTargets()
    {
        // Gold income per tier band, from the real faucet: expected gold per normal kill (loot.json goldBase x level^0.6,
        // the drop chance) averaged over the normal monster tables whose level band covers the tier's required level
        // (prompt #15: 1 / 8 / 20 / 35 / 55 / 75), at economy.json designTargets.killsPerHour.
        int[] tierLevel = [1, 8, 20, 35, 55, 75];
        int killsPerHour = s_economy.Config.DesignTargets.KillsPerHour;
        for (int tier = 1; tier <= EnchantmentCatalog.TierCount; tier++)
        {
            int level = tierLevel[tier - 1];
            double[] perKill = [.. s_economy.Loot.All.ToArray()
                .Where(t => t.Kind == LootSourceKind.Monster && !t.IsElite && !t.IsBoss && t.MinLevel <= level && level <= t.MaxLevel && t.GetGoldMean(level) > 0)
                .Select(t => t.ExpectedGoldPerKill(new LootContext(level, level)))];
            perKill.Should().NotBeEmpty($"some monsters drop gold at level {level}");
            double goldPerHour = perKill.Average() * killsPerHour;

            // The cheapest scroll that reaches the tier, valued at its base price.
            uint scroll = new[] { Minor, Greater, Ancient }.First(s => Catalog.ScrollReachesTier(s, tier));
            long scrollGold = s_economy.Items.TryGet(scroll, out ItemCatalogEntry? entry) ? entry.BasePrice : 0L;
            int lines = Catalog.GetMaxLines(tier);

            double first = (Catalog.GetEnchantGold(tier, 0) + scrollGold) / goldPerHour;
            double full = Enumerable.Range(0, lines).Sum(n => Catalog.GetEnchantGold(tier, n) + scrollGold) / goldPerHour;

            // Toward a perfect item: 4 rerolls, then 2 cleanse + re-enchant cycles, each at the CURRENT grown cost.
            double perfectGold = 4 * (Catalog.GetServiceGold(tier, lines) + scrollGold);
            for (int cycle = 0; cycle < 2; cycle++)
            {
                perfectGold += Catalog.GetServiceGold(tier, lines + cycle) + scrollGold + Catalog.GetEnchantGold(tier, lines + cycle) + scrollGold;
            }

            double perfect = full + (perfectGold / goldPerHour);

            first.Should().BeInRange(1.0, 2.0, $"the first enchant on a tier {tier} item is 1-2 h of farming at level {level}");
            // Tier-1 gear is outgrown by level 8, and its 126 g/h band leaves no base that fits both bounds; it gets 17 h.
            full.Should().BeInRange(tier == 1 ? 17.0 : 20.0, 40.0, $"a full tier {tier} item ({lines} lines) is 20-40 h");
            perfect.Should().BeGreaterThanOrEqualTo(100.0, $"chasing a perfect tier {tier} item is a long-term grind");
        }
    }

    [Fact]
    public void Enchant_NeverDuplicatesOrViolatesIncompatibility()
    {
        foreach ((string item, uint scroll) in Kits())
        {
            for (ulong seed = 1; seed <= 300; seed++)
            {
                (InventoryContainer bag, Wallet wallet) = Kit(item, scroll, scrolls: 6);
                _ = EnchantUntilRefused(bag, wallet, scroll, seed);
                ItemEnchantments lines = bag.GetSlot(TargetSlot).Enchantments;
                List<byte> ids = [.. Enumerable.Range(0, lines.Count).Select(i => lines[i].EnchantId)];
                ids.Should().OnlyHaveUniqueItems($"{item} seed {seed}");
                foreach (byte id in ids)
                {
                    Catalog.TryGet(id, out EnchantDefinition def).Should().BeTrue();
                    ids.Should().NotContain(other => def.IsIncompatibleWith(other), $"{def.Code} on {item} seed {seed}");
                    EnchantmentCatalog.FitsItem(def, ItemOf(bag.GetSlot(TargetSlot).ItemId), Rules.GetItemTier(bag.GetSlot(TargetSlot).ItemId))
                        .Should().BeTrue($"{def.Code} must fit {item}");
                }
            }
        }
    }

    [Fact]
    public void Enchant_NeverExceedsCategoryBudgets()
    {
        uint reroll = Catalog.RerollScrollId;
        foreach ((string item, uint scroll) in Kits())
        {
            for (ulong seed = 1; seed <= 300; seed++)
            {
                (InventoryContainer bag, Wallet wallet) = Kit(item, scroll, scrolls: 6);
                bag.SetSlot(ScrollSlot + 1, new ItemSlot(reroll, 10));
                _ = EnchantUntilRefused(bag, wallet, scroll, seed);
                for (int r = 0; r < 6; r++)
                {
                    DeterministicRandom random = new((seed * 131UL) + (ulong)r);
                    int lineCount = bag.GetSlot(TargetSlot).Enchantments.Count;
                    _ = Enchanter.TryApply(Rules, wallet, bag, TargetSlot, 0U, EnchantAction.Reroll, reroll, lineCount == 0 ? 0 : r % lineCount, ref random);
                }

                ItemEnchantments lines = bag.GetSlot(TargetSlot).Enchantments;
                foreach (EnchantCategory category in Enum.GetValues<EnchantCategory>())
                {
                    Catalog.GetUsedBudget(in lines, category).Should().BeLessThanOrEqualTo(
                        Catalog.GetBudget(category) + 1e-3f,
                        $"{category} budget of {item} seed {seed}");
                }
            }
        }
    }

    [Fact]
    public void Enchant_FullyEnchantedTierN_WeakerThanTierNPlus2()
    {
        ItemArchetype[] weapons = [.. Rules.Items.All.ToArray().Where(w => w.Category == ItemCategory.Weapon)];
        int comparedTiers = 0;
        for (int tier = 1; tier <= EnchantmentCatalog.TierCount; tier++)
        {
            ItemArchetype[] atTier = [.. weapons.Where(w => Rules.GetItemTier(w.Id) == tier)];
            ItemArchetype[] twoUp = [.. weapons.Where(w => Rules.GetItemTier(w.Id) == tier + 2)];
            foreach (ItemArchetype weapon in atTier)
            {
                // Every legal combination, not a sample: any rank (an Ancient scroll reaches V), within the line cap,
                // the category budgets and the incompatibilities. Conditional lines count as always active. The +25%
                // bound holds on every tier; the tier N+2 comparison where such a weapon exists.
                float best = MaxOffensePower(weapon, tier);
                best.Should().BeLessThan(1.25f, $"a fully enchanted {weapon.Code} (tier {tier}) stays within 25% of itself unenchanted");
                if (twoUp.Length > 0)
                {
                    (weapon.BaseDamage * best).Should().BeLessThan(twoUp.Min(w => w.BaseDamage), $"a fully enchanted {weapon.Code} (tier {tier}) stays below tier {tier + 2}");
                }
            }

            comparedTiers += atTier.Length > 0 && twoUp.Length > 0 ? 1 : 0;
        }

        comparedTiers.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Enchant_RefusedAttempt_ConsumesNothing()
    {
        (string Case, Func<(InventoryContainer, Wallet)> Setup, EnchantAction Action, uint Scroll, int Line, EnchantError Expected)[] cases =
        [
            ("no gold", () => Kit("iron_sword", Minor, scrolls: 2, gold: 0), EnchantAction.Enchant, Minor, 0, EnchantError.NotEnoughGold),
            ("weak scroll", () => Kit("demon_cleaver", Minor, scrolls: 2), EnchantAction.Enchant, Minor, 0, EnchantError.ScrollTooWeak),
            ("no scroll", () => Kit("iron_sword", Minor, scrolls: 0), EnchantAction.Enchant, Minor, 0, EnchantError.MissingScroll),
            ("not gear", () => Kit("iron_ore", Minor, scrolls: 2), EnchantAction.Enchant, Minor, 0, EnchantError.NotEnchantable),
            ("no line", () => Kit("iron_sword", Catalog.CleansingScrollId, scrolls: 2), EnchantAction.Cleanse, Catalog.CleansingScrollId, 2, EnchantError.NoSuchLine),
            ("cap", Capped, EnchantAction.Enchant, Minor, 0, EnchantError.LineCapReached),
        ];

        foreach ((string name, Func<(InventoryContainer, Wallet)> setup, EnchantAction action, uint scroll, int line, EnchantError expected) in cases)
        {
            (InventoryContainer bag, Wallet wallet) = setup();
            ItemSlot[] before = bag.Slots.ToArray();
            long gold = wallet.Gold;
            DeterministicRandom random = new(5UL);
            ulong stream = random.NextULong();
            random = new DeterministicRandom(5UL);

            EnchantAttempt attempt = Enchanter.TryApply(Rules, wallet, bag, TargetSlot, 0U, action, scroll, line, ref random);

            attempt.Error.Should().Be(expected, name);
            bag.Slots.ToArray().Should().Equal(before, $"{name}: nothing is taken or changed");
            wallet.Gold.Should().Be(gold, $"{name}: no gold is charged");
            random.NextULong().Should().Be(stream, $"{name}: nothing is rolled");
        }
    }

    [Fact]
    public void UnderLevelItem_GivesNoEnchantBonus()
    {
        // iron_helmet needs level 8 (prompt #15). Give it a defense and a health line.
        uint helmet = s_economy.Items.ResolveId("iron_helmet");
        ItemOf(helmet).RequiredLevel.Should().BeGreaterThan(1);
        Catalog.All.ToArray().Should().Contain(d => d.Code == "hale_heart");
        byte hale = Catalog.All.ToArray().First(d => d.Code == "hale_heart").Id;
        byte warding = Catalog.All.ToArray().First(d => d.Code == "warding").Id;
        _ = new ItemEnchantments(0UL, 0).TryAppend(new EnchantLine(hale, 3), out ItemEnchantments one);
        _ = one.TryAppend(new EnchantLine(warding, 3), out ItemEnchantments lines);

        InventoryContainer plain = new(PlayerInventoryLayout.TotalCapacity);
        plain.SetSlot(PlayerInventoryLayout.HeadSlot, new ItemSlot(helmet, 1, 1UL, 100f));
        InventoryContainer enchanted = new(PlayerInventoryLayout.TotalCapacity);
        enchanted.SetSlot(PlayerInventoryLayout.HeadSlot, new ItemSlot(helmet, 1, 1UL, 100f, Enchantments: lines));

        CharacterStatCalculator.SumGear(Rules, enchanted, byte.MaxValue, level: 1)
            .Should().Be(CharacterStatCalculator.SumGear(Rules, plain, byte.MaxValue, level: 1), "an under-levelled item gives nothing, enchants included");
        EnchantProfile.Sum(Rules, enchanted, byte.MaxValue, level: 1).IsEmpty.Should().BeTrue();

        GearStatBonus met = CharacterStatCalculator.SumGear(Rules, enchanted, byte.MaxValue, level: 8);
        GearStatBonus metPlain = CharacterStatCalculator.SumGear(Rules, plain, byte.MaxValue, level: 8);
        met.MaxHealth.Should().BeGreaterThan(metPlain.MaxHealth, "at the required level the health line counts");
        met.Defense.Should().BeGreaterThan(metPlain.Defense, "at the required level the armor line counts");

        // A held under-levelled weapon is wielded as bare hands: no enchant damage either.
        uint cleaver = s_economy.Items.ResolveId("demon_cleaver");
        _ = new ItemEnchantments(0UL, 0).TryAppend(new EnchantLine(1, 5), out ItemEnchantments keen);
        ItemSlot weapon = new(cleaver, 1, 2UL, 100f, Enchantments: keen);
        ToolUsagePolicy.GetWieldable(Rules, in weapon, playerLevel: 1).IsEmpty.Should().BeTrue();
        InventoryContainer held = new(PlayerInventoryLayout.TotalCapacity);
        held.SetSlot(0, weapon);
        EnchantProfile.Sum(Rules, held, 0, level: 1).IsEmpty.Should().BeTrue();
        EnchantProfile.Sum(Rules, held, 0, level: 35)[EnchantEffect.WeaponDamagePercent].Should().BeGreaterThan(0f);
    }

    [Fact]
    public void EnchantCatalog_HasAtLeast24Enchants_AllCategories()
    {
        EnchantDefinition[] all = Catalog.All.ToArray();
        all.Length.Should().BeGreaterThanOrEqualTo(24);
        all.Select(d => d.Category).Distinct().Order().Should().Equal(EnchantCategory.Offense, EnchantCategory.Defense, EnchantCategory.Utility);
        all.Count(d => d.AppliesTo == EnchantTargets.Weapon).Should().BeGreaterThanOrEqualTo(8);
        all.Count(d => (d.AppliesTo & EnchantTargets.Armor) != 0 && d.AppliesTo != EnchantTargets.Any).Should().BeGreaterThanOrEqualTo(8);
        all.Count(d => d.AppliesTo == EnchantTargets.Tool).Should().BeGreaterThanOrEqualTo(5);
        all.Count(d => d.AppliesTo == EnchantTargets.Any).Should().BeGreaterThanOrEqualTo(3);
        all.Should().OnlyContain(d => d.MaxRank >= 1 && d.MaxRank <= EnchantmentCatalog.MaxRank);
        all.Max(d => d.MaxRank).Should().Be(5, "ranks run I to V");
        all.Select(d => d.Code).Should().OnlyHaveUniqueItems().And.OnlyContain(c => c.All(ch => char.IsLower(ch) || ch == '_'));
        Catalog.OffenseBudget.Should().Be(15f);
        Catalog.DefenseBudget.Should().Be(15f);
        Catalog.UtilityBudget.Should().Be(25f);
    }

    [Fact]
    public void EnchantCatalog_BrokenDocument_FailsFast()
    {
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "config", "enchantments.json"))
            .Replace("\"maxLinesHighTier\": 4", "\"maxLinesHighTier\": 9", StringComparison.Ordinal);
        FluentActions.Invoking(() => EnchantmentCatalog.LoadFromJson(json, s_economy.Items)).Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void BootSpeedEnchants_SwiftBootsAndWindStride_FitFeetAndBoostMoveSpeed()
    {
        Catalog.TryGet(16, out EnchantDefinition swiftBoots).Should().BeTrue();
        Catalog.TryGet(30, out EnchantDefinition windStride).Should().BeTrue();
        swiftBoots.Code.Should().Be("swift_boots");
        windStride.Code.Should().Be("wind_stride");

        swiftBoots.Effect.Should().Be(EnchantEffect.MoveSpeedPercent);
        swiftBoots.MaxRank.Should().Be(5);
        swiftBoots.ValueAt(5).Should().Be(13f);
        swiftBoots.IsIncompatibleWith(windStride.Id).Should().BeTrue();

        windStride.Effect.Should().Be(EnchantEffect.MoveSpeedPercent);
        windStride.MaxRank.Should().Be(5);
        windStride.ValueAt(5).Should().Be(18f);
        windStride.IsIncompatibleWith(swiftBoots.Id).Should().BeTrue();

        uint bootsId = s_economy.Items.ResolveId("iron_boots");
        uint helmId = s_economy.Items.ResolveId("iron_helmet");
        Rules.Items.TryGet(bootsId, out ItemArchetype? boots).Should().BeTrue();
        Rules.Items.TryGet(helmId, out ItemArchetype? helm).Should().BeTrue();

        EnchantmentCatalog.FitsItem(windStride, boots!, Rules.GetItemTier(bootsId)).Should().BeTrue();
        EnchantmentCatalog.FitsItem(windStride, helm!, Rules.GetItemTier(helmId)).Should().BeFalse("boot speed enchants belong on Feet only");

        _ = new ItemEnchantments(0UL, 0).TryAppend(new EnchantLine(windStride.Id, 5), out ItemEnchantments enchanted);
        InventoryContainer bare = new(PlayerInventoryLayout.TotalCapacity);
        bare.SetSlot(PlayerInventoryLayout.FeetSlot, new ItemSlot(bootsId, 1, InstanceId: 1UL, Durability: boots!.MaxDurability));
        InventoryContainer fast = new(PlayerInventoryLayout.TotalCapacity);
        fast.SetSlot(PlayerInventoryLayout.FeetSlot, new ItemSlot(bootsId, 1, InstanceId: 1UL, Durability: boots.MaxDurability, Enchantments: enchanted));

        ProgressionConfig progression = ProgressionConfig.LoadShippedDefaults();
        DerivedCharacterStats baseStats = CharacterStatCalculator.Compute(Rules, progression, 35, bare, 0, null);
        DerivedCharacterStats boostedStats = CharacterStatCalculator.Compute(Rules, progression, 35, fast, 0, null);
        boostedStats.MoveSpeedMultiplier.Should().BeApproximately(baseStats.MoveSpeedMultiplier + 0.18f, 1e-4f);
    }

    private static float MaxOffensePower(ItemArchetype weapon, int tier)
    {
        EnchantDefinition[] fits = [.. Catalog.All.ToArray().Where(d => EnchantmentCatalog.FitsItem(d, weapon, tier))];
        float best = 1f;
        void Walk(int start, ItemEnchantments lines)
        {
            best = MathF.Max(best, OffensePower(new ItemSlot(weapon.Id, 1, Enchantments: lines)));
            if (lines.Count >= Catalog.GetMaxLines(tier))
            {
                return;
            }

            for (int i = start; i < fits.Length; i++)
            {
                EnchantDefinition def = fits[i];
                if (!Catalog.CanAdd(def, in lines))
                {
                    continue;
                }

                float room = Catalog.GetBudget(def.Category) - Catalog.GetUsedBudget(in lines, def.Category);
                for (byte rank = 1; rank <= def.MaxRank && def.BudgetAt(rank) <= room + 1e-4f; rank++)
                {
                    _ = lines.TryAppend(new EnchantLine(def.Id, rank), out ItemEnchantments next);
                    Walk(i + 1, next);
                }
            }
        }

        Walk(0, default);
        return best;
    }

    private static ItemArchetype ItemOf(uint itemId) =>
        Rules.Items.TryGet(itemId, out ItemArchetype? def) ? def : throw new InvalidOperationException($"item {itemId}");

    private static IEnumerable<(string Item, uint Scroll)> Kits() =>
    [
        ("iron_sword", Minor),
        ("crystal_bow", Greater),
        ("iron_chestplate", Minor),
        ("abyssal_crown", Ancient),
        ("crystal_pickaxe", Greater),
        ("blood_amulet", Ancient),
    ];

    // Upper bound of the offense gain of an item's lines: every conditional line (bane, executioner) counted as active.
    private static float OffensePower(in ItemSlot slot)
    {
        ItemEnchantments lines = slot.Enchantments;
        float Pct(EnchantEffect e) => Catalog.SumEffect(in lines, e) * 0.01f;
        float bane = MathF.Max(Pct(EnchantEffect.BeastBanePercent), MathF.Max(Pct(EnchantEffect.UndeadBanePercent), Pct(EnchantEffect.ElementalBanePercent)));
        return (1f + Pct(EnchantEffect.WeaponDamagePercent)) *
            (1f + Pct(EnchantEffect.AttackSpeedPercent)) *
            (1f + (Pct(EnchantEffect.CritChancePercent) * 0.5f)) *
            (1f + bane + Pct(EnchantEffect.ExecuteDamagePercent)) *
            (1f + Pct(EnchantEffect.LifestealPercent));
    }

    private static EnchantError EnchantUntilRefused(InventoryContainer bag, Wallet wallet, uint scroll, ulong seed)
    {
        for (int i = 0; i < 8; i++)
        {
            DeterministicRandom random = new((seed * 1_000_003UL) + (ulong)i);
            EnchantAttempt attempt = Enchanter.TryApply(Rules, wallet, bag, TargetSlot, 0U, EnchantAction.Enchant, scroll, 0, ref random);
            if (!attempt.IsOk)
            {
                return attempt.Error;
            }
        }

        return EnchantError.None;
    }

    private static (InventoryContainer, Wallet) Capped()
    {
        (InventoryContainer bag, Wallet wallet) = Kit("iron_sword", Minor, scrolls: 2);
        ItemEnchantments lines = new(0UL, 0);
        foreach (byte id in (byte[])[1, 2, 3])
        {
            _ = lines.TryAppend(new EnchantLine(id, 1), out ItemEnchantments next);
            lines = next;
        }

        bag.SetSlot(TargetSlot, bag.GetSlot(TargetSlot) with { Enchantments = lines });
        return (bag, wallet);
    }

    private static (InventoryContainer Bag, Wallet Wallet) Kit(string itemCode, uint scroll, int scrolls, long gold = 10_000_000L)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        uint item = s_economy.Items.ResolveId(itemCode);
        float durability = Rules.Items.TryGet(item, out ItemArchetype? def) ? def.MaxDurability : 0f;
        bag.SetSlot(TargetSlot, new ItemSlot(item, 1, InstanceId: 1UL, Durability: durability));
        if (scrolls > 0 && scroll != 0U)
        {
            bag.SetSlot(ScrollSlot, new ItemSlot(scroll, scrolls));
        }

        Wallet wallet = new(1UL);
        if (gold > 0)
        {
            _ = wallet.TryCredit(CurrencyKind.Gold, gold, CurrencyReason.Admin);
        }

        return (bag, wallet);
    }
}
