// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.Config;
using Carbon.Economy.Mail;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>Postage of a letter and how long it waits (ADR-110 D3).</summary>
public sealed class MailRulesTests
{
    [Theory]
    [InlineData(0, 0L, 20L)]
    [InlineData(1, 0L, 50L)]
    [InlineData(4, 0L, 140L)]
    [InlineData(2, 500L, 90L)]
    [InlineData(0, 49L, 20L)]
    [InlineData(4, 100_000_000L, 2_000_140L)]
    public void Postage_WithTheShippedRates_ChargesPerStackAndTwoPercentOfTheGold(int stacks, long gold, long postage) =>
        Assert.Equal(postage, MailRules.Postage(ShippedConfig.Economy.Mail, stacks, gold));

    [Fact]
    public void ALetter_WaitsTheConfiguredDays_CountedFromWhenItIsWritten()
    {
        MailConfig config = new() { KeepDays = 3 };

        Assert.Equal(259_200_000L, MailRules.KeepMs(config));
        Assert.Equal(259_201_000L, MailRules.ExpiresAt(config, 1_000L));
    }
}
