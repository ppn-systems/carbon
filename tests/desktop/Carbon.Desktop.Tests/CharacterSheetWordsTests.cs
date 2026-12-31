// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Entities.Growth;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Sockets;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Progression.Rewards;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The words of the character sheet: whole, from the synced rules, and no abbreviations in Vietnamese.</summary>
[Collection("GameText")]
public sealed partial class CharacterSheetWordsTests : IDisposable
{
    private readonly ILocalizer _previous = GameText.Current;

    private readonly SubstituteWorldSession _world = new();

    public void Dispose()
    {
        GameText.Current = _previous;
        ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    // A localizer of its own: switching the shared one would outlive the test.
    private static void Speak(string code)
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
        _ = localizer.SetLanguage(code);
        GameText.Current = localizer;
    }

    [Fact]
    public void ATipOfArmour_SaysTheRuleOfTheConfig()
    {
        Speak("en");
        DerivedCharacterStats stats = default(DerivedCharacterStats) with { Defense = 120f };
        SheetValue armour = SheetValues.All.Single(static v => v.LabelKey == "stat.def");

        string shipped = armour.Tip(new SheetReading(stats, ProgressionConfig.LoadShippedDefaults(), 10));
        string changed = armour.Tip(new SheetReading(stats, With(cap: 0.6f), 10));

        shipped.Should().Contain("120").And.Contain("55%").And.Contain("75%");
        changed.Should().Contain("55%").And.Contain("60%").And.NotContain("75%");
    }

    [Fact]
    public void APriceThatCannotBePaid_IsSaidInTheQuestion()
    {
        Speak("en");
        SyncedProgressionConfig progression = new();
        byte[] bytes = File.ReadAllBytes(RepositoryPaths.ConfigFile("progression.json"));
        _ = progression.Apply(new ConfigCatalog(1, [new ConfigCatalogEntry("progression", ConfigContentHash.Compute(bytes), 1, bytes)]));
        _world.Inner.Progression.Returns(progression);
        _world.Inner.LocalPlayerPotential.Returns(1UL);
        AttributeQuestion question = new(_world);
        question.Open(PrimaryAttributeId.Attack, 0d);

        UiDialogContent content = question.Ask(_world, progression.Current!, 10).Content;

        content.ConfirmDisabled.Should().BeTrue();
        content.Subject.Should().EndWith("potential, you have 1");
    }

    [Fact]
    public void ATipBeforeTheLastRealm_SaysTheLimitGoes_NotZeroPoints()
    {
        Speak("en");
        ProgressionConfig config = ProgressionConfig.LoadShippedDefaults();
        ulong power = config.PowerRealms.Tiers[^2].MinPower;
        ulong last = config.PowerRealms.Tiers[^1].MinPower;
        int index = Enumerable.Range(0, CharacterStatsPreview.Attributes.Length).First(i =>
            config.AttributeSteps.GetEffectiveMaxSteps(CharacterStatsPreview.Attributes[i], power) > 0U
            && config.AttributeSteps.GetEffectiveMaxSteps(CharacterStatsPreview.Attributes[i], last) == 0U);
        _world.Inner.LocalPlayerPower.Returns(power);
        CharacterStatsPreview preview = new();
        _ = preview.Update(config, ItemRules.LoadShippedDefaults(), stage: 1, potential: 0UL, [], [], 0, hovered: null);

        string tip = new SheetTips(new PotentialHeader()).Text(_world, preview, new SheetTipTarget(SheetTipKind.Attribute, index, default));

        tip.Should().Contain("removes the limit").And.NotContain("up to 0");
    }

    [Fact]
    public void NoVietnameseWordOfASheet_IsAnAbbreviation()
    {
        string[] sections = ["[attribute]", "[stat]", "[skill]", "[character]"];
        string? section = null;
        List<string> offenders = [];
        foreach (string line in File.ReadLines(Path.Combine(RepositoryPaths.Root, "resources", "localization", "vi.ini")))
        {
            if (line.StartsWith('['))
            {
                section = line.Trim();
                continue;
            }

            int equals = line.IndexOf('=', StringComparison.Ordinal);
            if (equals > 0 && section is not null && sections.Contains(section) && Abbreviation().IsMatch(line[(equals + 1)..]))
            {
                offenders.Add(line);
            }
        }

        offenders.Should().BeEmpty();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryLabelOfTheSheet_Fits(string code)
    {
        Speak(code);
        using BitmapFont font = PriceLineFitTests.Bake(code);
        ProgressionConfig config = ProgressionConfig.LoadShippedDefaults();
        CharacterSheetLayout layout = CharacterSheetLayout.For(1280, 720);

        // Far above what the shipped rules give: large pools, capped shares and a preview's arrow before the number.
        DerivedCharacterStats highest = new(
            99_999f, 99_999f, 9_999f, 99_999f, 99.99f, 1.4f, 99.99f, 99_999f, 0.5f, 2.5f, 1.5f, 99_999f, 999.9f, 999.9f);
        SheetReading reading = new(highest, config, 99);
        for (int i = 0; i < SheetValues.All.Length; i++)
        {
            SheetValue value = SheetValues.All[i];
            float word = font.MeasureString(GameText.Get(value.LabelKey), scale: UiMetrics.CaptionScale).Width;
            float number = font.MeasureString(value.Write(reading), scale: UiMetrics.BodyScale).Width;

            (word + number + 16f + (UiMetrics.Space1 * 2f)).Should().BeLessThanOrEqualTo(
                layout.ValueRow(i).Width, $"{GameText.Get(value.LabelKey)} {value.Write(reading)}");
        }

        const string Name = "bartholomewvale12345";
        float scale = SheetHeroCard.NameScale(font, Name, layout.Name.Width);
        font.MeasureString(Name, scale: scale).Width.Should().BeLessThanOrEqualTo(layout.Name.Width, "a name of 20 letters is read whole");
        foreach (PrimaryAttributeId attribute in CharacterStatsPreview.Attributes)
        {
            string gain = StatText.Gain(config.Attributes.Get(attribute)!);
            font.MeasureString(gain, scale: UiMetrics.CaptionScale).Width.Should().BeLessThanOrEqualTo(AttributeList.LineWidth(in layout), gain);
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void TheGainsOfAFullKit_AreReadWhole(string code)
    {
        Speak(code);
        using BitmapFont font = PriceLineFitTests.Bake(code);
        CharacterSheetLayout layout = CharacterSheetLayout.For(1280, 720);
        GemBonus worn = default;
        worn.Add(GemStat.PowerGainPercent, 31.5f);
        worn.Add(GemStat.PotentialGainPercent, 43.5f);
        worn.Add(GemStat.GoldGainPercent, 31.5f);
        KillGains gains = default;
        gains.Follow(in worn);

        string line = new KillGainsLine().Text(in gains);

        float scale = KillGainsLine.ScaleFor(font, line, layout.Hint.Width);
        font.MeasureString(line, scale: scale).Width.Should().BeLessThanOrEqualTo(layout.Hint.Width + 1f, line);
        scale.Should().BeGreaterThanOrEqualTo(UiMetrics.CaptionScale * 0.8f, "smaller than that it is no longer read: {0}", line);
    }

    private static ProgressionConfig With(float cap)
    {
        string json = File.ReadAllText(RepositoryPaths.ConfigFile("progression.json"));
        return ProgressionConfig.LoadFromJson(Cap().Replace(json, "${1}" + cap.ToString(System.Globalization.CultureInfo.InvariantCulture), 1));
    }

    [GeneratedRegex(@"\b(HP|MP|ST|TN|SM)\b")]
    private static partial Regex Abbreviation();

    [GeneratedRegex(@"(""physical""[^}]*?""cap""\s*:\s*)[0-9.]+")]
    private static partial Regex Cap();
}
