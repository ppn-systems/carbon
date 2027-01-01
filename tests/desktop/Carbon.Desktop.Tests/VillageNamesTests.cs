// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.App.Abstractions.Localization;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The names of villages in both languages (ADR-152 D2, D3).</summary>
[Collection("GameText")]
public sealed class VillageNamesTests
{
    private static readonly string[] s_languages = ["en", "vi"];

    private static Localizer Language(string code)
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
        localizer.SetLanguage(code).Should().BeTrue();
        return localizer;
    }

    [Fact]
    public void EveryLand_HasFortyEightNamesInEachLanguageAndNoneTwice()
    {
        foreach (string code in s_languages)
        {
            Localizer localizer = Language(code);
            List<string> names = [];
            foreach (VillageStyle style in Enum.GetValues<VillageStyle>())
            {
                for (int number = 0; number < VillageNaming.Count; number++)
                {
                    localizer.TryGet(VillageNames.Key(style, number), out string name).Should().BeTrue($"{code} {style} {number}");
                    names.Add(name);
                }
            }

            names.Should().HaveCount(4 * VillageNaming.Count).And.OnlyHaveUniqueItems();
        }
    }

    [Theory]
    [InlineData(PointOfInterestKind.RiverVillage, "temperate")]
    [InlineData(PointOfInterestKind.DesertVillage, "desert")]
    [InlineData(PointOfInterestKind.SnowVillage, "snow")]
    [InlineData(PointOfInterestKind.SwampVillage, "swamp")]
    public void Of_TwoClientsOfTwoLanguages_ShowTheSameLineOfTheList(PointOfInterestKind kind, string land)
    {
        const ulong seed = 1337UL;
        int number = VillageNaming.Number(seed, 160, 160);
        string key = $"village_name.{land}_{number:D2}";
        ILocalizer before = GameText.Current;
        try
        {
            string[] shown = new string[s_languages.Length];
            for (int i = 0; i < s_languages.Length; i++)
            {
                GameText.Current = Language(s_languages[i]);
                shown[i] = VillageNames.Of(seed, kind, 160, 160);
                shown[i].Should().Be(GameText.Get(key));
            }

            shown.Distinct().Should().HaveCount(2, "each language has its own words for the line");
        }
        finally
        {
            GameText.Current = before;
        }
    }

    [Fact]
    public void Of_AskedAgain_MakesNoString()
    {
        _ = VillageNames.Of(1337UL, PointOfInterestKind.SnowVillage, 160, 160);

        AllocationResult result = AllocationProbe.Measure(200, 200, i => _ = VillageNames.Of(1337UL, PointOfInterestKind.SnowVillage, i * 320, -i * 320));

        result.Bytes.Should().Be(0, result.ToString());
    }
}
