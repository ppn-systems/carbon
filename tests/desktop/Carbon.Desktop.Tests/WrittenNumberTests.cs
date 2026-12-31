// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Activities.Festivals;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Character.Attributes;
using Carbon.Desktop.Hud.Chat.Messages;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy.Seasons;
using Carbon.Items.Catalog;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>ADR-141: what a player reads as a number, in the two shipped languages.</summary>
[Collection(GameTextGroup.Name)]
public sealed class WrittenNumberTests : IDisposable
{
    private readonly ILocalizer _previous = GameText.Current;

    public void Dispose() => GameText.Current = _previous;

    [Theory]
    [InlineData("en", "Create Guild (3,160 Gold)")]
    [InlineData("vi", "Lập bang (3.160 vàng)")]
    public void Price_IsGroupedWithTheMarkOfTheLanguage(string language, string expected)
    {
        Speak(language);

        SocialGuildCreatePage.CreateLabel(3160U).Should().Be(expected);
    }

    [Theory]
    [InlineData("en", "SM 1.9M")]
    [InlineData("vi", "SM 1,9M")]
    public void CompactPower_IsCutNeverRoundedUp(string language, string expected)
    {
        Speak(language);

        SocialTimeFormatter.LevelAndClass(1_999_999UL, classId: byte.MaxValue).Should().Be(expected);
    }

    [Theory]
    [InlineData("en", "3.5%")]
    [InlineData("vi", "3,5%")]
    public void Percentage_WithAFraction_TakesTheDecimalMark(string language, string expected)
    {
        Speak(language);
        DerivedCharacterStats stats = default(DerivedCharacterStats) with { CritChance = 0.035f };
        SheetReading reading = new(stats, ProgressionConfig.LoadShippedDefaults(), 1);

        SheetValues.All.Single(static v => v.LabelKey == "stat.crit").Write(reading).Should().Be(expected);
    }

    [Theory]
    [InlineData("en", "1m 30s")]
    [InlineData("vi", "1 phút 30 giây")]
    public void LengthOfTime_IsNeverRoundedToALongerUnit(string language, string expected)
    {
        Speak(language);

        DurationTextFormatter.Format(90f).Should().Be(expected);
    }

    [Theory]
    [InlineData("en", 8.0, "8 s")]
    [InlineData("en", 7.5, "7.5 s")]
    [InlineData("vi", 8.0, "8 giây")]
    [InlineData("vi", 7.5, "7,5 giây")]
    public void Cooldown_HasNoDecimalTail(string language, double seconds, string expected)
    {
        Speak(language);

        GameText.Format("hud.skills.val_seconds", new TextArg("n", seconds, decimals: 1)).Should().Be(expected);
    }

    [Theory]
    [InlineData("en", "You need 12,500 gold.")]
    [InlineData("vi", "Bạn cần 12.500 vàng.")]
    public void Notice_WithGold_GroupsTheDigitsTheServerSent(string language, string expected)
    {
        Speak(language);

        Notice(SystemNoticeKind.InsufficientGold, "12500").Should().Be(expected);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void Notice_WithAPlace_LeavesTheCoordinatesAsTheyAre(string language)
    {
        Speak(language);

        Notice(SystemNoticeKind.WanderingTraderArrived, "12500", "-3400").Should().Contain("(12500, -3400)");
    }

    [Theory]
    [InlineData("en", "Power: 12,345,678")]
    [InlineData("vi", "Sức mạnh: 12.345.678")]
    public void ExactPower_GroupsEveryThreeDigits(string language, string expected)
    {
        Speak(language);

        GameText.Format("character.power_exact", new TextArg("power", 12_345_678UL))
            .Should().Be(expected);
    }

    [Theory]
    [InlineData("en", "1,200 ")]
    [InlineData("vi", "1.200 ")]
    public void SeasonPrice_IsGroupedBeforeTheTokenName(string language, string expected)
    {
        Speak(language);
        Festival festival = FestivalCatalog.Embedded.Get(SeasonKind.Christmas)!;

        new FestivalShopLabels().Price(new SyncedItemCatalog(), festival, 0, 1200, GameText.Current.Version)
            .Should().StartWith(expected);
    }

    [Fact]
    public void LanguageSwitch_RewritesACachedNumber()
    {
        Speak("en");
        Localizer localizer = (Localizer)GameText.Current;
        CharacterStatsPreview preview = new();
        _ = preview.Update(
            ProgressionConfig.LoadShippedDefaults(), ItemRules.LoadShippedDefaults(), stage: 1, potential: 0UL, [], [], 0, hovered: null);
        SheetValueTexts texts = new();
        int regen = SheetValues.All.IndexOf(SheetValues.All.Single(static v => v.LabelKey == "stat.hp_regen"));
        texts.Refresh(preview);
        string english = texts.Get(regen, out _);
        FestivalShopLabels shop = new();
        SyncedItemCatalog items = new();
        Festival festival = FestivalCatalog.Embedded.Get(SeasonKind.Christmas)!;
        shop.Price(items, festival, 0, 1200, localizer.Version).Should().StartWith("1,200 ");

        localizer.SetLanguage("vi").Should().BeTrue();

        texts.Refresh(preview);
        texts.Get(regen, out _).Should().NotBe(english);
        shop.Price(items, festival, 0, 1200, localizer.Version).Should().StartWith("1.200 ");
    }

    private static string Notice(SystemNoticeKind kind, params string[] args) =>
        ChatLineFormatter.FormatNotice(new ChatLine { Channel = ChatChannel.System, NoticeKind = kind, Args = args });

    private static void Speak(string language)
    {
        Localizer localizer = EnglishText.Create();
        localizer.SetLanguage(language).Should().BeTrue();
        GameText.Current = localizer;
    }
}
