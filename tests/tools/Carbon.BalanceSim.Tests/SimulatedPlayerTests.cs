// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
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
    [InlineData("enchant_scroll_greater", 40L)]
    [InlineData("enchant_scroll_ancient", 8L)]
    [InlineData("blessed_forge_scroll", 32L)]
    public void Run_StocksScrolls_PastTheFirstHeldUnit(string code, long atLeast)
    {
        uint scroll = s_content.Value.Economy.Items.ResolveId(code);

        s_run.Value.Stock.Obtained(scroll).Should().BeGreaterThanOrEqualTo(atLeast);
    }

    [Theory]
    [InlineData(1_000L, false)]
    [InlineData(10_000L, true)]
    public void TryTakeEnchantScroll_BeforeTheKitIsDone_TakesScrollOnlyWithTheGold(long gold, bool taken)
    {
        ProgressionSimulator player = new(s_content.Value, BalanceProfile.Fast);
        uint scroll = s_content.Value.Economy.Items.ResolveId("enchant_scroll_minor");
        player.Stock.Obtain(scroll, 1L);
        player.Wallet.Restore(gold, 0, 0);

        player.TryTakeEnchantScroll(scroll, enchantGold: 500L, kitDone: false).Should().Be(taken);

        player.Stock.Count(scroll).Should().Be(taken ? 0L : 1L);
        player.Wallet.Gold.Should().Be(gold);
    }
}
