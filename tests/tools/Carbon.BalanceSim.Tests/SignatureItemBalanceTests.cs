// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>The boss signature items in the balance simulation (prompt 127): kills to get one, and the 5 % rule.</summary>
public sealed class SignatureItemBalanceTests
{
    [Fact]
    public void Measure_ShippedConfig_NoPieceBreaksTheFivePercentRule()
    {
        BalanceContent content = BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory);
        BalanceProfile profile = BalanceProfile.Fast;
        CombatModel combat = new(content, profile);
        GearLadder ladder = new(content.Economy.ItemRules.ItemCatalog, profile.TargetLevel, content.Economy.ItemRules.ItemSets);
        BuildSearch search = new(content, profile, combat, ladder);

        IReadOnlyList<SignatureRow> rows = SignatureItemModel.Measure(content, combat, search, ladder);
        List<Violation> violations = [];
        SignatureItemModel.Check(rows, violations);

        rows.Should().HaveCount(10);
        rows.Should().OnlyContain(r => r.Strength > 0.9d && r.Strength <= 1.05d + 1e-9 && r.Crafted.Length > 0);
        rows.Should().OnlyContain(r => r.DropKills == 50d && r.Kills < r.CraftKills);
        violations.Should().NotContain(v => v.Severity == Severity.Critical);
    }

    [Theory]
    [InlineData(1.06, 20, Severity.Critical)]
    [InlineData(1.00, 9, Severity.Warning)]
    [InlineData(1.00, 36, Severity.Warning)]
    internal void Check_PieceTooStrongOrOffTarget_IsFlagged(double strength, double kills, Severity severity)
    {
        List<Violation> violations = [];
        SignatureItemModel.Check([new SignatureRow("boss", "piece", 4, 50d, 20d, kills, "crafted", strength)], violations);

        violations.Should().ContainSingle().Which.Severity.Should().Be(severity);
    }

    [Theory]
    [InlineData(0.02, 0d, 6, 5, 50d)]
    [InlineData(0d, 1d, 1, 5, 5d)]
    [InlineData(0.5, 1d, 1, 2, 1.5d)]
    [InlineData(0d, 0.5, 1, 1, 2d)]
    public void ExpectedKills_TakesWhicheverRouteComesFirst(double drop, double chance, int rolls, int trophies, double expected) =>
        SignatureItemModel.ExpectedKills(drop, chance, rolls, trophies).Should().BeApproximately(expected, 1e-9);
}
