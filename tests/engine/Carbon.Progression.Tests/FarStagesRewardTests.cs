// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text.Json.Nodes;
using Carbon.Progression.Config;
using Carbon.Progression.Rewards;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Progression.Tests;

/// <summary>
/// ADR-186: above <c>farStages.fromStage</c> every way of being paid grows the reward by the same factor per stage of the
/// lower of monster and payee, and at or below it nothing changes. The growth here is 1 % a stage, from stage 155.
/// </summary>
public sealed class FarStagesRewardTests
{
    private const ulong Base = 100_000UL;
    private static readonly ProgressionConfig s_far = Load(0.01d);
    private static readonly ProgressionConfig s_flat = Load(0d);

    [Theory]
    [InlineData(154, 154, 0)]
    [InlineData(155, 155, 0)]
    [InlineData(156, 156, 1)]
    [InlineData(300, 300, 145)]
    [InlineData(300, 156, 1)] // The payee far below the monster counts the payee's stage.
    [InlineData(290, 300, 135)]
    [InlineData(300, 154, 0)]
    public void EveryWayOfBeingPaid_GrowsByTheFarStages(int monster, int payee, int stagesAbove)
    {
        double factor = Math.Pow(1.01d, stagesAbove);

        Hit(s_far, monster, payee).Should().BeApproximately(Hit(s_flat, monster, payee) * factor, 2d + (Hit(s_flat, monster, payee) * 1e-4));
        LastBlow(s_far, monster, payee).Should().BeApproximately(LastBlow(s_flat, monster, payee) * factor, 2d + (LastBlow(s_flat, monster, payee) * 1e-4));
        PartyShare(s_far, monster, payee).Should().BeApproximately(PartyShare(s_flat, monster, payee) * factor, 2d + (PartyShare(s_flat, monster, payee) * 1e-4));
        WorldBoss(s_far, monster, payee).Should().BeApproximately(WorldBoss(s_flat, monster, payee) * factor, 2d + (WorldBoss(s_flat, monster, payee) * 1e-4));
        WorldBoss(s_flat, monster, payee).Should().BePositive();
    }

    [Fact]
    public void Kill_OfAMonsterFarBelowThePayee_StaysWithoutPay() =>
        s_far.KillReward.ScaleKillReward(Base, 156, 300).Should().Be(s_flat.KillReward.ScaleKillReward(Base, 156, 300));

    [Theory]
    [InlineData("fromStage", "0", "fromStage")]
    [InlineData("growthPerStage", "-0.1", "growthPerStage")]
    [InlineData("growthPerStage", "0.11", "growthPerStage")]
    [InlineData("fromStage", null, "fromStage")]
    [InlineData("growthPerStage", null, "growthPerStage")]
    [InlineData(null, null, "farStages")]
    public void LoadFromJson_MissingOrImpossibleFarStages_IsRefusedByName(string? name, string? value, string named)
    {
        Action load = () => ProgressionConfig.LoadFromJson(Edited(kill =>
        {
            if (name is null)
            {
                kill.Remove("farStages");
            }
            else if (value is null)
            {
                kill["farStages"]!.AsObject().Remove(name);
            }
            else
            {
                kill["farStages"]![name] = JsonNode.Parse(value);
            }
        }));

        load.Should().Throw<Exception>().WithMessage($"*{named}*");
    }

    private static double Hit(ProgressionConfig config, int monster, int payee)
    {
        ulong granted = 0UL;
        float pending = 0f;
        return config.KillReward.ComputeHitReward(Base, 1000f, monster, payee, new LandedHit(500f, IsKilled: false), ref granted, ref pending);
    }

    private static double LastBlow(ProgressionConfig config, int monster, int payee)
    {
        ulong granted = 0UL;
        float pending = 0f;
        return config.KillReward.ComputeHitReward(Base, 1000f, monster, payee, new LandedHit(1000f, IsKilled: true), ref granted, ref pending);
    }

    private static double PartyShare(ProgressionConfig config, int monster, int payee)
    {
        double carry = 0d;
        return PartyRewardSplit.Pay(config.KillReward, PartyRewardSplit.ShareUnits(Base, 3), monster, payee, ref carry);
    }

    // What a claimed world boss share pays (WorldBossShareDeeds).
    private static double WorldBoss(ProgressionConfig config, int monster, int payee) => config.KillReward.ScaleKillReward(Base, monster, payee);

    private static ProgressionConfig Load(double growth) =>
        ProgressionConfig.LoadFromJson(Edited(kill => kill["farStages"]!["growthPerStage"] = growth));

    private static string Edited(Action<JsonObject> edit)
    {
        JsonNode document = JsonNode.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "progression.json")))!;
        edit(document["experience"]!["kill"]!.AsObject());
        return document.ToJsonString();
    }
}
