// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Items.Catalog;
using Carbon.Items.LuckyWheel;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>
/// Validation tests for the public <see cref="LuckyWheelTable"/> layout (<c>lucky_wheel.json</c>, ADR-082),
/// including the structural guarantee that drop-rate <c>weight</c> fields are rejected from client-synced documents.
/// </summary>
public sealed class LuckyWheelTableTests
{
    [Fact]
    public void ShippedDefaults_Load16WedgeMultiPrizeLuckyWheelLayout_WithZeroWeightExposure()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        LuckyWheelTable table = rules.LuckyWheel;

        table.IsConfigured.Should().BeTrue();
        table.TicketItemCode.Should().Be("lucky_spin_ticket");
        table.TicketItemId.Should().Be(369U);
        table.SingleSpinCost.Should().Be(1);
        table.MultiSpinCount.Should().Be(10);
        table.MultiSpinCost.Should().Be(10);
        table.Wedges.Length.Should().Be(16);
        table.MaxGoldPerSpin.Should().Be(1_000);
        table.MaxDiamondsPerSpin.Should().Be(30);

        table.TryGetTicketCost(1, out int oneCost).Should().BeTrue();
        oneCost.Should().Be(1);
        table.TryGetTicketCost(10, out int tenCost).Should().BeTrue();
        tenCost.Should().Be(10);
        table.TryGetTicketCost(5, out _).Should().BeFalse();

        string shippedJson = ItemRules.ReadShippedDocument("lucky_wheel.json");
        shippedJson.Should().NotContain("\"weight\"", "client-embedded lucky_wheel.json must never carry server drop-rate weights");
    }

    [Theory]
    [InlineData("""
        {"version":1,"ticketItem":"missing_ticket","wedges":[
          {"id":0,"code":"a","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":1,"code":"b","rewardKind":"diamond","amount":5,"rarity":"rare"},
          {"id":2,"code":"c","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":3,"code":"d","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":4,"code":"e","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":5,"code":"f","rewardKind":"gold","amount":100,"rarity":"uncommon"}]}
        """, "missing_ticket")]
    [InlineData("""
        {"version":1,"ticketItem":"lucky_spin_ticket","wedges":[
          {"id":0,"code":"a","rewardKind":"item","item":"enchant_scroll_ancient","amount":99,"rarity":"legendary"},
          {"id":1,"code":"b","rewardKind":"diamond","amount":5,"rarity":"rare"},
          {"id":2,"code":"c","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":3,"code":"d","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":4,"code":"e","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":5,"code":"f","rewardKind":"gold","amount":100,"rarity":"uncommon"}]}
        """, "maxStack")]
    [InlineData("""
        {"version":1,"ticketItem":"lucky_spin_ticket","wedges":[
          {"id":0,"code":"dup","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":1,"code":"dup","rewardKind":"diamond","amount":5,"rarity":"rare"},
          {"id":2,"code":"c","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":3,"code":"d","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":4,"code":"e","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":5,"code":"f","rewardKind":"gold","amount":100,"rarity":"uncommon"}]}
        """, "duplicated")]
    [InlineData("""
        {"version":1,"ticketItem":"lucky_spin_ticket","wedges":[
          {"id":0,"code":"a","rewardKind":"gold","amount":100,"weight":10,"rarity":"uncommon"},
          {"id":1,"code":"b","rewardKind":"diamond","amount":5,"rarity":"rare"},
          {"id":2,"code":"c","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":3,"code":"d","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":4,"code":"e","rewardKind":"gold","amount":100,"rarity":"uncommon"},
          {"id":5,"code":"f","rewardKind":"gold","amount":100,"rarity":"uncommon"}]}
        """, "weight")]
    public void LoadFromJson_InvalidOrWeightLeakingConfigurations_FailLoudly(string json, string expectedMessagePart)
    {
        ItemCatalog catalog = ItemRules.LoadShippedDefaults().ItemCatalog;
        Action act = () => LuckyWheelTable.LoadFromJson(json, catalog);
        act.Should().Throw<InvalidDataException>().WithMessage($"*{expectedMessagePart}*");
    }
}
