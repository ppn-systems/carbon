// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Auction;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.LuckyWheel;
using Carbon.Desktop.Hud.Mail;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Hud.Trade;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Progression.Achievements;
using Carbon.Progression.Config;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Every price or fee drawn in a fixed width is whole, in both languages, at the largest value the game allows: the
/// auction's highest price (100,000,000), the gold cap (2,000,000,000) and the last steps of each attribute.
/// </summary>
[Collection(GameTextGroup.Name)]
public sealed class PriceLineFitTests : IDisposable
{
    // Initialize changes the language of the localizer itself, so putting that object back does not restore it.
    private readonly string _language = GameText.Current.Language;

    public void Dispose() => _ = GameText.Current.SetLanguage(_language);

    private const long MaxGold = 2_000_000_000L;
    private const long MaxPrice = 100_000_000L;
    private const float Body = UiMetrics.BodyScale;
    private const float Small = UiMetrics.CaptionScale;

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryPriceLine_FitsItsBox(string code)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            _ = GameText.Initialize(code);
            using BitmapFont font = Bake(code);
            List<string> wrong = [];
            foreach ((string text, float room, float scale) in Lines())
            {
                float width = font.MeasureString(text, scale: scale).Width;
                if (width > room)
                {
                    wrong.Add(string.Create(CultureInfo.InvariantCulture, $"{text}: {width:F0} > {room:F0}"));
                }
            }

            wrong.Should().BeEmpty();
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void AchievementProgress_StaysClearOfTheTitleButton(string code)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            _ = GameText.Initialize(code);
            using BitmapFont font = Bake(code);
            CodexAchievementsLayout layout = new(CodexModalLayout.Compute(1280, 720));
            float width = layout.ProgressWidth(titled: true);
            (layout.ListBounds.X + CodexAchievementsLayout.TickWidth + width).Should().BeLessThanOrEqualTo(layout.UseTitleRect(0).X);
            foreach (AchievementDefinition row in AchievementCatalog.Embedded.Achievements)
            {
                font.MeasureString(string.Create(CultureInfo.InvariantCulture, $"{row.Goal}/{row.Goal}"), scale: Body)
                    .Width.Should().BeLessThanOrEqualTo(width, "the count is never cut");
            }
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void AchievementTitleReward_IsShownWholeBeforeAndAfterItIsEarned(string code)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            _ = GameText.Initialize(code);
            using BitmapFont font = Bake(code);
            CodexAchievementsLayout layout = new(CodexModalLayout.Compute(1280, 720));
            foreach (AchievementDefinition row in AchievementCatalog.Embedded.Achievements.Where(static row => row.Title.Length > 0))
            {
                TextArg title = new("title", AchievementText.Title(row.Title));
                string progress = GameText.Format(
                    "achievement.counter." + AchievementText.CounterKey(row.Counter), new TextArg("count", row.Goal), new TextArg("goal", row.Goal));
                string open = GameText.Format("codex.achievements.grants_title", new TextArg("progress", progress), title);
                string earned = GameText.Format("codex.achievements.title_reward", title);

                font.MeasureString(open, scale: Body).Width.Should().BeLessThanOrEqualTo(layout.ProgressWidth(titled: false), open);
                font.MeasureString(earned, scale: Body).Width.Should().BeLessThanOrEqualTo(layout.ProgressWidth(titled: true), earned);
            }
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void AuctionRow_TimeAndPrice_DoNotPrintOverEachOther(string code)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            _ = GameText.Initialize(code);
            using BitmapFont font = Bake(code);
            string time = DurationTextFormatter.Format((48 * 3600) - 1);
            float timeEnd = AuctionLayout.TimeX + font.MeasureString(time, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width;

            // The price ends 8 units before Buy, with its coin before it.
            AuctionLayout layout = AuctionLayout.For(1280, 720);
            float priceEnd = layout.Buy(0).X - layout.FoundRow(0).X - 8f;
            float coin = 14f;
            float priceStart = priceEnd - font.MeasureString(MaxPrice.ToString("N0", CultureInfo.InvariantCulture), TextLayoutOptions.Default, Body).Width - coin;

            timeEnd.Should().BeLessThan(priceStart, $"'{time}' is read whole beside the highest price");
            (AuctionLayout.SellerX + AuctionLayout.SellerWidth).Should().BeLessThan(AuctionLayout.TimeX);
            AuctionLayout.NameRight.Should().BeLessThan(AuctionLayout.AmountRight);
            AuctionLayout.AmountRight.Should().BeLessThan(AuctionLayout.SellerX);
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void AttributeRow_PriceAndGain_AreReadWhole(string code)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            _ = GameText.Initialize(code);
            using BitmapFont font = Bake(code);
            ProgressionConfig config = ProgressionConfig.LoadShippedDefaults();
            CharacterSheetLayout layout = CharacterSheetLayout.For(1280, 720);
            float width = AttributeList.LineWidth(in layout);

            // The sign of Potential and the cross of a price that cannot be paid stand before the number.
            const float signs = 11f + 8f;

            foreach (PrimaryAttributeId attribute in CharacterStatsPreview.Attributes)
            {
                AttributeCostConfig curve = config.AttributeSteps.GetAttributeCost(attribute);
                uint steps = curve.IsCapped ? curve.MaxSteps - 1U : 1_000U;
                string price = NumberText.English.Quantity(curve.ComputeBatchCost(steps, 1));
                float priceWidth = font.MeasureString(price, scale: UiMetrics.BodyScale).Width;

                string gain = StatText.Gain(config.Attributes.Get(attribute)!);
                string name = $"{StatText.NameOf(attribute)}  {steps}/{steps + 1U}";

                font.MeasureString(gain, scale: Small).Width.Should().BeLessThanOrEqualTo(width, $"{attribute}: {gain} is not cut");
                (font.MeasureString(name, scale: UiMetrics.BodyScale).Width + priceWidth + signs + UiMetrics.Space1)
                    .Should().BeLessThanOrEqualTo(width, $"{name} and {price} share the first line");
            }
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void RespecQuestion_EachLineOfItsBody_FitsTheDialog(string code)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            _ = GameText.Initialize(code);
            using BitmapFont font = Bake(code);
            float room = UiDialogLayout.For(1280, 720, hasCell: false, hasStepper: false).Body.Width;
            string[] lines =
            [
                Format("character.respec_cost_item", "count", "999"),
                GameText.Get("character.respec_cost_creative"),
                GameText.Get("character.respec_note"),
                GameText.Get("character.respec_sources"),
            ];

            foreach (string line in lines)
            {
                font.MeasureString(line, scale: UiMetrics.BodyScale).Width.Should().BeLessThanOrEqualTo(room, line);
            }
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    /// <summary>Each line with its largest value, the width its widget gives it and the scale it is drawn at.</summary>
    private static IEnumerable<(string Text, float Room, float Scale)> Lines()
    {
        // Label left, the amount with its coin right.
        float sell = AuctionLayout.For(1280, 720).SaleLine(0).Width - 90f;
        yield return (GameText.Get("auction.sell.fee"), sell, UiMetrics.CaptionScale);
        yield return (GameText.Get("auction.sell.tax"), sell, UiMetrics.CaptionScale);
        yield return (GameText.Get("auction.sell.proceeds"), sell, UiMetrics.CaptionScale);
        yield return (GameText.Get("auction.sell.need_item"), AuctionLayout.For(1280, 720).Price.Width, Body);
        yield return (GameText.Get("auction.sell.need_price"), AuctionLayout.For(1280, 720).Price.Width, Body);
        yield return (GameText.Get("auction.error.price_out_of_range"), AuctionLayout.For(1280, 720).Price.Width, Body);

        // Label left, the amount with its coin right.
        float cost = MailLayout.For(1280, 720).Cost(0).Width - 110f;
        yield return (GameText.Get("mail.postage"), cost, UiMetrics.CaptionScale);
        yield return (GameText.Get("mail.total"), cost, UiMetrics.CaptionScale);

        string gold = MaxGold.ToString("N0", CultureInfo.InvariantCulture);


        // The button says the price itself; the two spaces stand for the coin sign.
        float socket = ForgeAnvilLayout.GetForgeButtonRect(0f, 0f).Width - UiMetrics.Space2;
        yield return ($"{GameText.Get("forge.socket.insert")}   {gold}", socket, Body);
        yield return ($"{GameText.Get("forge.socket.remove")}   {gold}", socket, Body);

        // The last vault level of economy.json.
        string vault = 150_000L.ToString("N0", CultureInfo.InvariantCulture);
        GuildVaultLayout donation = GuildVaultLayout.For(1280, 720);
        yield return (Format("guild_vault.donate", "gold", "1,000"), donation.Donate(1).Width - UiMetrics.Space2, Body);
        yield return (Format("guild_vault.donate_rest", "gold", vault), donation.Donate(2).Width - UiMetrics.Space2, Body);
        yield return (Format("guild_vault.donate_confirm", "gold", vault), donation.Confirm.Width - UiMetrics.Space2, Body);

        PlayerModalLayout training = PlayerModalTabs.ComputeSkillsLayout(1280, 720);
        yield return (Format("skill_master.cancel_btn", "diamonds", 0), SkillMasterModalWidget.GetCancelButtonRect(in training).Width - UiMetrics.Space2, Body);
        yield return (Format("skill_master.skip_btn", "diamonds", 999), SkillMasterModalWidget.GetSkipButtonRect(in training).Width - UiMetrics.Space2, Body);

        float spin = LuckyWheelLayout.For(1280, 720).SpinOne.Width - UiMetrics.Space2;
        yield return (Format("lucky_wheel.spin_one", "cost", 999), spin, Body);
        yield return (GameText.Format("lucky_wheel.spin_multi", new TextArg("count", 10), new TextArg("cost", 999)), spin, Body);

        TradeModalLayout trade = TradeModalLayout.For(1280, 720, 0, 0);
        float total = trade.BuyTotal.Width - 16f; // the coin takes the rest
        yield return (MaxGold.ToString("N0", CultureInfo.InvariantCulture), total, Body);

        RectangleF submit = GuildCreateLayout.For(new RectangleF(0f, 0f, SocialContentWidth(), 400f)).Submit;
        yield return (Format("social.guild.create_cost", "gold", MaxGold.ToString("N0", CultureInfo.InvariantCulture)), submit.Width - UiMetrics.Space2, Body);

        yield return (Format("season.shop.price", "count", 999), 260f, Small);

        // Balances are told compactly; the diamond cap is 1,000,000.
        PlayerModalLayout skills = PlayerModalTabs.ComputeSkillsLayout(1280, 720);
        string balance = NumberText.English.Compact(999_990_000_000_000UL);
        yield return (
            GameText.Format("skill_master.wallet", new TextArg("power", balance), new TextArg("tn", balance), new TextArg("diamonds", NumberText.English.Compact(1_000_000UL))),
            SkillMasterModalWidget.StatusWidth(in skills),
            Body);

        ProgressionConfig config = ProgressionConfig.LoadShippedDefaults();
        config.SkillTraining.TryGetScaled(7, 2, out ulong power, out ulong potential, out int seconds, out _, out _).Should().BeTrue();
        RectangleF text = ClassSkillsLayout.GetCardTextRect(in skills, 0);
        yield return (
            GameText.Format(
                "skill_master.req_line",
                new TextArg("power", NumberText.English.Compact(power)),
                new TextArg("tn", NumberText.English.Compact(potential)),
                new TextArg("time", DurationTextFormatter.Format(seconds))),
            text.Width,
            Small);
    }

    private static float SocialContentWidth() =>
        SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(1280, 720)).Width;

    private static string Format(string key, string name, long value) => GameText.Format(key, new TextArg(name, value));

    private static string Format(string key, string name, string value) => GameText.Format(key, new TextArg(name, value));

    internal static BitmapFont Bake(string code)
    {
        LocaleInfo locale = GameText.Current.Locales.Single(info => info.Code == code);
        return TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(locale));
    }
}
