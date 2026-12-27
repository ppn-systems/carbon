// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Scaling;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;
using Carbon.Creatures.Spawning.Config;

namespace Carbon.Creatures.Tests;

/// <summary>
/// Characterizes the config-driven rank table against the formulas that used to be hard-coded in
/// <see cref="MonsterRankPolicy"/>, and covers the server-only champion affixes.
/// </summary>
public sealed class MonsterRanksConfigTests
{
    private static readonly float[,] s_legacyTiers =
    {
        { 1f, 1f, 1f, 1f, 1f, 0, 0 },
        { 1.35f, 1.15f, 1.10f, 1.03f, 1.45f, 0, 0 },
        { 1.85f, 1.32f, 1.20f, 1.07f, 2.20f, 1, 1 },
        { 2.60f, 1.52f, 1.32f, 1.11f, 3.40f, 2, 1 },
        { 3.60f, 1.80f, 1.50f, 1.16f, 5.00f, 3, 2 },
        { 1.00f, 1.00f, 1.00f, 1.00f, 2.00f, 0, 1 },
    };

    public static TheoryData<string> Sources => new() { "default", "shipped" };

    [Theory]
    [MemberData(nameof(Sources))]
    public void RollRank_EveryRollDistanceAndTime_MatchesTheLegacyFormula(string source)
    {
        MonsterRanksConfig ranks = Load(source);
        foreach (bool elite in new[] { false, true })
        {
            foreach (bool night in new[] { false, true })
            {
                for (float distance = 0f; distance <= 4000f; distance += 250f)
                {
                    for (int i = 0; i < 1000; i++)
                    {
                        float roll = (i + 0.5f) / 1000f;
                        MonsterRankPolicy.RollRank(ranks, false, elite, distance, night, roll).Should().Be(
                            LegacyRollRank(elite, distance, night, roll),
                            $"elite={elite} night={night} distance={distance} roll={roll}");
                    }
                }
            }
        }

        MonsterRankPolicy.RollRank(ranks, true, false, 0f, false, 0.5f).Should().Be(MonsterRank.Boss);
    }

    [Theory]
    [MemberData(nameof(Sources))]
    public void Tiers_EveryRank_MatchTheLegacyTable(string source)
    {
        MonsterRanksConfig ranks = Load(source);
        ScaledMonsterStats baseStats = new(10, 0, 100f, 10f, 5f, 120f, false);
        for (int r = 0; r <= (int)MonsterRank.Boss; r++)
        {
            MonsterRank rank = (MonsterRank)r;
            ScaledMonsterStats ranked = MonsterRankPolicy.ApplyRank(ranks, in baseStats, rank);
            ranked.MaxHealth.Should().BeApproximately(100f * s_legacyTiers[r, 0], 1e-3f, rank.ToString());
            ranked.Damage.Should().BeApproximately(10f * s_legacyTiers[r, 1], 1e-4f, rank.ToString());
            ranked.Armor.Should().BeApproximately(5f * s_legacyTiers[r, 2], 1e-4f, rank.ToString());
            ranked.MoveSpeed.Should().BeApproximately(120f * s_legacyTiers[r, 3], 1e-3f, rank.ToString());
            MonsterRankPolicy.GetExperienceMultiplier(ranks, rank).Should().BeApproximately(s_legacyTiers[r, 4], 1e-5f);
            MonsterRankPolicy.GetBonusLootRolls(ranks, rank).Should().Be((int)s_legacyTiers[r, 5]);
            MonsterRankPolicy.GetStatusProcLevelBonus(ranks, rank).Should().Be((int)s_legacyTiers[r, 6]);
        }
    }

    [Fact]
    public void RollAffixes_ShippedChampionAndMythic_RollOneAndTwoDistinctAffixes()
    {
        MonsterRanksConfig ranks = CreatureTestData.LoadSpawning().Ranks;
        DeterministicRandom rng = new(42UL);
        int[] seen = new int[ranks.Affixes.Count];
        for (int i = 0; i < 400; i++)
        {
            MonsterRankPolicy.RollAffixes(ranks, MonsterRank.Elite, ref rng).Should().Be(0, "only champions and mythics carry affixes");
            byte champion = MonsterRankPolicy.RollAffixes(ranks, MonsterRank.Champion, ref rng);
            byte mythic = MonsterRankPolicy.RollAffixes(ranks, MonsterRank.Mythic, ref rng);
            byte.PopCount(champion).Should().Be(1);
            byte.PopCount(mythic).Should().Be(2, "a mythic rolls two different affixes");
            for (int a = 0; a < seen.Length; a++)
            {
                seen[a] += (mythic >> a) & 1;
            }
        }

        seen.Should().OnlyContain(count => count > 100, "every affix is rolled with a fair share");
    }

    [Fact]
    public void RollAffixes_SameSeed_IsDeterministic()
    {
        MonsterRanksConfig ranks = CreatureTestData.LoadSpawning().Ranks;
        DeterministicRandom a = new(7UL);
        DeterministicRandom b = new(7UL);
        for (int i = 0; i < 50; i++)
        {
            MonsterRankPolicy.RollAffixes(ranks, MonsterRank.Mythic, ref a).Should().Be(MonsterRankPolicy.RollAffixes(ranks, MonsterRank.Mythic, ref b));
        }
    }

    [Fact]
    public void ApplyAffixes_StoneskinAndFrenzied_ScaleArmorAndSpeedOnly()
    {
        MonsterRanksConfig ranks = CreatureTestData.LoadSpawning().Ranks;
        int frenzied = IndexOf(ranks, "frenzied");
        int stoneskin = IndexOf(ranks, "stoneskin");
        ScaledMonsterStats stats = new(10, 0, 100f, 10f, 5f, 120f, false);

        ScaledMonsterStats result = MonsterRankPolicy.ApplyAffixes(ranks, in stats, (byte)((1 << frenzied) | (1 << stoneskin)));

        result.Armor.Should().BeApproximately(5f * ranks.Affixes[stoneskin].ArmorMultiplier, 1e-4f);
        result.MoveSpeed.Should().BeApproximately(120f * ranks.Affixes[frenzied].MoveSpeedMultiplier, 1e-3f);
        result.MaxHealth.Should().Be(100f);
        result.Damage.Should().Be(10f);
        MonsterRankPolicy.ApplyAffixes(ranks, in stats, 0).Should().Be(stats);
    }

    [Theory]
    [InlineData("\"affixCount\": 2", "\"affixCount\": 9", "*affixCount*")]
    [InlineData("{ \"rank\": \"Boss\", ", "{ \"rank\": \"Mythic\", ", "*tiers[5]*Boss*")]
    [InlineData("\"procChance\": 0.35, ", "", "*procEffectKey*")]
    [InlineData("\"fallback\": \"Elite\"", "\"fallback\": \"Boss\"", "*eliteSpecies*fallback*")]
    public void FromJson_InvalidRanks_ThrowsInvalidDataException(string find, string replace, string message)
    {
        string json = CreatureTestData.SpawningJson.Replace(find, replace, StringComparison.Ordinal);
        json.Should().NotBe(CreatureTestData.SpawningJson, "the test must actually mutate the shipped file");

        Action load = () => SpawningCompiler.LoadFromJson(json);

        load.Should().Throw<InvalidDataException>().WithMessage(message);
    }

    private static MonsterRanksConfig Load(string source) =>
        source == "default" ? new MonsterRanksConfig() : CreatureTestData.LoadSpawning().Ranks;

    private static int IndexOf(MonsterRanksConfig ranks, string id)
    {
        for (int i = 0; i < ranks.Affixes.Count; i++)
        {
            if (ranks.Affixes[i].Id == id)
            {
                return i;
            }
        }

        throw new InvalidOperationException(id);
    }

    // Verbatim copy of the hard-coded roll before ranks moved to spawning.json.
    private static MonsterRank LegacyRollRank(bool isEliteSpecies, float originDistance, bool isNight, float roll01)
    {
        float distT = Math.Clamp(originDistance / 3200f, 0f, 1f);
        float nightBoost = isNight ? 1f : 0f;
        float r = Math.Clamp(roll01, 0f, 0.999999f);

        if (isEliteSpecies)
        {
            float mythicCut = 0.08f + (0.07f * distT) + (0.04f * nightBoost);
            float champCut = mythicCut + 0.24f + (0.08f * distT);
            return r < mythicCut
                ? MonsterRank.Mythic
                : (r < champCut ? MonsterRank.Champion : MonsterRank.Elite);
        }

        float mythicChance = 0.008f + (0.022f * distT) + (0.008f * nightBoost);
        float champChance = 0.030f + (0.050f * distT) + (0.020f * nightBoost);
        float eliteChance = 0.075f + (0.075f * distT) + (0.035f * nightBoost);
        float veteranChance = 0.160f + (0.060f * distT) + (0.040f * nightBoost);

        if (r < mythicChance)
        {
            return MonsterRank.Mythic;
        }

        r -= mythicChance;
        if (r < champChance)
        {
            return MonsterRank.Champion;
        }

        r -= champChance;
        if (r < eliteChance)
        {
            return MonsterRank.Elite;
        }

        r -= eliteChance;
        return r < veteranChance ? MonsterRank.Veteran : MonsterRank.Normal;
    }
}
