// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Activities.Festivals;
using Carbon.Desktop.Hud.Economy.Auction;
using Carbon.Desktop.Hud.Economy.LuckyWheel;
using Carbon.Desktop.Hud.Economy.PlayerTrade;
using Carbon.Desktop.Hud.Economy.Smelting;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Desktop.Hud.Economy.Trade;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Each window in which goods change hands fits a 1280x720 screen, and its names and refusals fit, in both languages.</summary>
[Collection(GameTextGroup.Name)]
public sealed class GoodsWindowFitTests
{
    private const int Width = 1280;
    private const int Height = 720;

    public static TheoryData<string> Windows => ["trade", "chest27", "chest54", "vault", "furnace", "player trade", "auction", "mail", "festival", "wheel"];

    [Theory]
    [MemberData(nameof(Windows))]
    public void EveryGoodsWindow_IsInsideTheScreen(string window)
    {
        RectangleF rect = window switch
        {
            "trade" => TradeModalLayout.For(Width, Height, 16, 0, 36).Window,
            "chest27" => ChestLayout.For(Width, Height).Window,
            "chest54" => ChestLayout.For(Width, Height, 54).Window,
            "vault" => GuildVaultLayout.For(Width, Height).Window,
            "furnace" => FurnaceLayout.For(Width, Height).Window,
            "player trade" => PlayerTradeLayout.For(Width, Height).Window,
            "auction" => AuctionLayout.For(Width, Height).Window,
            "mail" => MailLayout.For(Width, Height).Window,
            "festival" => FestivalWindowLayout.Panel(Width, Height, FestivalWindowLayout.MaxRows),
            _ => LuckyWheelLayout.For(Width, Height).Window,
        };

        rect.X.Should().BeGreaterThanOrEqualTo(0f);
        rect.Y.Should().BeGreaterThanOrEqualTo(0f);
        rect.Right.Should().BeLessThanOrEqualTo(Width);
        rect.Bottom.Should().BeLessThanOrEqualTo(Height);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void TitlesAndRefusals_FitTheirRoom(string code)
    {
        ILocalizer previous = GameText.Current;
        try
        {
            // A localizer of its own: choosing a language on the shared one would outlast the test.
            Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
            _ = localizer.SetLanguage(code);
            GameText.Current = localizer;
            using BitmapFont font = PriceLineFitTests.Bake(code);
            List<string> wrong = [];
            foreach (string kind in new[] { "merchant", "blacksmith", "ore_broker", "provisioner", "scroll_merchant", "wanderer", "general" })
            {
                Measure(wrong, font, GameText.Get("trade.title_" + kind), 324f, UiMetrics.TitleScale);
            }

            GuildVaultLayout vault = GuildVaultLayout.For(Width, Height);
            Measure(
                wrong, font, GameText.Format("guild_vault.title", new TextArg("level", "12")),
                vault.Close.X - vault.Window.X - 32f, UiMetrics.TitleScale);
            foreach (string refusal in new[]
            {
                "failed", "failed_bag_changed", "failed_bag_full", "failed_not_sellable", "failed_prices_changed",
                "failed_sold_out", "failed_too_far", "failed_wallet_full", "not_enough_gold", "not_enough_diamonds", "prices_changed", "enhanced_warning",
                "favorite_warning",
            })
            {
                Measure(wrong, font, GameText.Get("trade_basket." + refusal), 330f, UiMetrics.BodyScale);
            }

            wrong.Should().BeEmpty();
        }
        finally
        {
            GameText.Current = previous;
        }
    }

    private static void Measure(List<string> wrong, BitmapFont font, string text, float room, float scale)
    {
        float width = font.MeasureString(text, TextLayoutOptions.Default, scale).Width;
        if (width > room)
        {
            wrong.Add(string.Create(CultureInfo.InvariantCulture, $"{text}: {width:F0} > {room:F0}"));
        }
    }
}
