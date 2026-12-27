// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Text.Json.Nodes;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Definitions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>The simulated character plays no worse than a player would.</summary>
public sealed class SimulatedPlayerTests
{
    private static readonly Lazy<BalanceContent> s_content = new(() => BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory));
    private static readonly Lazy<SimulationResult> s_run = new(() => new ProgressionSimulator(s_content.Value, BalanceProfile.Fast).Run());

    [Theory]
    // Species that go on into the far lands share the kills with the harpies and salamanders, whose parts the scrolls
    // are scribed from: storm feathers and ember shards fall by about half. Casters' bolts are magical, as in the game,
    // which moves where the character hunts: still past the first held unit, by one.
    [InlineData("enchant_scroll_greater", 36L)]
    [InlineData("enchant_scroll_ancient", 2L)]
    [InlineData("blessed_forge_scroll", 32L)]
    public void Run_StocksScrolls_PastTheFirstHeldUnit(string code, long atLeast)
    {
        uint scroll = s_content.Value.Economy.Items.ResolveId(code);

        s_run.Value.Stock.Obtained(scroll).Should().BeGreaterThanOrEqualTo(atLeast);
    }

    [Fact]
    public void RecordAffordableKits_WalletAndStockCoveringAWholeKit_RecordsTheStage()
    {
        ProgressionSimulator player = new(s_content.Value, BalanceProfile.Fast);
        GearMilestones milestones = new(player.Ladder, new CraftPlanner(s_content.Value.Economy), player.State);
        player.State.Hero.Level = 7;
        milestones.RecordAffordableKits();
        milestones.Row(1, 0, 0).AffordableLevel.Should().Be(0, "nothing is held yet");

        foreach (ItemCatalogEntry item in s_content.Value.Economy.Items.All.ToArray())
        {
            if (item.Category == ItemCategory.Resource)
            {
                player.State.Stock.Obtain(item.Id, 10_000L);
            }
        }

        player.State.Wallet.Restore(10_000_000L, 0, 0);
        milestones.RecordAffordableKits();

        milestones.Row(1, 0, 0).AffordableLevel.Should().Be(7);
    }

    [Theory]
    [InlineData(1_000L, false)]
    [InlineData(10_000L, true)]
    public void TryTakeEnchantScroll_BeforeTheKitIsDone_TakesScrollOnlyWithTheGold(long gold, bool taken)
    {
        ProgressionSimulator player = new(s_content.Value, BalanceProfile.Fast);
        uint scroll = s_content.Value.Economy.Items.ResolveId("enchant_scroll_minor");
        player.State.Stock.Obtain(scroll, 1L);
        player.State.Wallet.Restore(gold, 0, 0);

        player.Forging.TryTakeEnchantScroll(scroll, enchantGold: 500L, kitDone: false).Should().Be(taken);

        player.State.Stock.Count(scroll).Should().Be(taken ? 0L : 1L);
        player.State.Wallet.Gold.Should().Be(gold);
    }

    [Fact]
    public void Candidates_SteelBuild_NeverOffersAMagicFocusAsItsWeapon()
    {
        ProgressionSimulator player = new(s_content.Value, BalanceProfile.Fast);

        Enumerable.Range(1, player.Ladder.TierCount)
            .SelectMany(tier => player.Wardrobe.Candidates(tier, 0))
            .Should().NotBeEmpty().And.OnlyContain(weapon => (weapon.Capabilities & ToolCapabilities.MagicFocus) == 0);
    }

    [Fact]
    public void Run_CheapHigherTierPiece_IsWornAndReportedAsTierSkip()
    {
        BalanceContent content = WithCheapChest(tier: 3);
        BalanceReportData data = BalanceAnalysis.Analyze(content, BalanceProfile.Fast);

        data.Run.GearTiers[1].SkippedSlots.Should().BeGreaterThan(0);
        data.Critical.Should().Contain(v => v.Kind == "tier-skip" && v.Subject == "tier 2");
    }

    // The shipped config with the kit chest piece of one tier costing a single log.
    private static BalanceContent WithCheapChest(int tier)
    {
        GearLadder ladder = new(s_content.Value.Economy.Items, BalanceProfile.Fast.TargetLevel, s_content.Value.Economy.ItemRules.ItemSets);
        int chest = Array.IndexOf(GearLadder.Slots, EquipmentSlotKind.Chest);
        string code = ladder.Kit(tier, chest)!.Code;
        return EditedConfig.Load("recipes.json", recipes =>
        {
            foreach (JsonNode recipe in recipes["recipes"]!.AsArray().Select(r => r!))
            {
                if ((string?)recipe["outputs"]![0]!["item"] == code)
                {
                    recipe["ingredients"] = new JsonArray(new JsonObject { ["item"] = "wood_log", ["qty"] = 1 });
                }
            }
        });
    }
}
