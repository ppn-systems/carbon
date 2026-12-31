// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Crafting.Enchanting;
using Carbon.Desktop.Hud.Crafting.Enhancing;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Economy.Trade;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Characterization of the modal layouts extracted from their widgets (Crafting, Trade, Enchanting, Settings, Forge,
/// Inventory): every expected rectangle below was read from the widget's own geometry functions before the move, so
/// the extracted layouts must keep drawing and hit-testing on exactly the same pixels.
/// </summary>
public sealed class HudModalLayoutCharacterizationTests
{
    [Fact]
    public void CraftingModalLayout_At720p_IsPinned()
    {
        PlayerModalLayout small = PlayerModalTabs.ComputeCraftingLayout(1280, 720);

        Expect(CraftingModalLayout.GetTabsRect(in small), 296f, 126f, 688f, 28f);
        Expect(CraftingModalLayout.GetReadyRect(in small), 296f, 162f, 72f, 28f);
        Expect(CraftingModalLayout.GetSearchRect(in small), 376f, 162f, 220f, 28f);
        Expect(CraftingModalLayout.GetListCardRect(in small), 296f, 198f, 300f, 426f);
        Expect(CraftingModalLayout.GetRightPaneRect(in small), 604f, 162f, 380f, 462f);
        Expect(CraftingModalLayout.GetStageRect(in small), 616f, 174f, 96f, 96f);
        Expect(CraftingModalLayout.GetIngredientRect(in small, 0), 616f, 278f, 356f, 24f);
        Expect(CraftingModalLayout.GetStepperRect(in small), 616f, 552f, 144f, 28f);
        Expect(CraftingModalLayout.GetCraftButtonRect(in small), 832f, 584f, 140f, 32f);
    }

    [Fact]
    public void TradeModalLayout_At720p_StandsAsDesigned()
    {
        TradeModalLayout layout = TradeModalLayout.For(1280, 720, 12, 2, saleLines: 7, saleScroll: 1);

        Expect(layout.Window, 232f, 94f, 816f, 532f);
        Expect(layout.Goods, 248f, 140f, 324f, 470f);
        Expect(layout.Bag.Card, 580f, 140f, 452f, 242f);
        Expect(layout.Sale, 580f, 390f, 452f, 220f);
        layout.StockRows.Should().Be(8);
        layout.FirstStock.Should().Be(2);
        layout.SaleRows.Should().Be(5);
        layout.GoodsScroll.Should().BeTrue();
        layout.SaleScroll.Should().BeTrue();
        layout.StockRow(7).Bottom.Should().BeLessThanOrEqualTo(layout.GoodsStatus.Y);
        layout.SaleRow(4).Bottom.Should().BeLessThanOrEqualTo(layout.SaleStatus.Y);
        layout.Buy.Bottom.Should().BeLessThanOrEqualTo(layout.Goods.Bottom);
        layout.Sell.Bottom.Should().BeLessThanOrEqualTo(layout.Sale.Bottom);
    }

    [Fact]
    public void TradeModalLayout_CaptionsAndButtonRows_StandInLine()
    {
        TradeModalLayout layout = TradeModalLayout.For(1280, 720, 12, 0);

        (layout.GoodsCaption.Y - layout.Goods.Y).Should().Be(UiMetrics.CardInset);
        (layout.Bag.Grid.Origin.Y - layout.Bag.Card.Y).Should().Be(UiMetrics.CardInset);
        (layout.SaleCaption.Y - layout.Sale.Y).Should().Be(UiMetrics.CardInset);
        (layout.Goods.Bottom - layout.Buy.Bottom).Should().Be(10f);
        (layout.Sale.Bottom - layout.Sell.Bottom).Should().Be(10f);
        layout.Window.Height.Should().BeLessThanOrEqualTo(540f);
        layout.Sale.Bottom.Should().Be(layout.Goods.Bottom);
    }

    [Fact]
    public void TradeModalLayout_ScrollPastTheEnd_ClampsToTheLastPage()
    {
        TradeModalLayout.For(1280, 720, 5, 3).FirstStock.Should().Be(0);
        TradeModalLayout.For(1280, 720, 20, 99).FirstStock.Should().Be(12);
        TradeModalLayout.For(1280, 720, 0, 0, saleLines: 36, saleScroll: 99).FirstSale.Should().Be(31);
        TradeModalLayout.For(1280, 500, 0, 0).Window.Y.Should().Be(0f, "a short window pins the panel to the top");
    }

    [Fact]
    public void EnchantingLayout_StacksLinesAndScrollsInTheWorkCard()
    {
        Expect(EnchantingLayout.LineRect(10f, 20f, 3), 254f, 444f, 448f, 34f);
        Expect(EnchantingLayout.ChoiceRect(10f, 20f, 4), 666f, 284f, 36f, 36f);
    }

    [Fact]
    public void SettingsModalLayout_MatchesThePreExtractionWidget()
    {
        Expect(SettingsModalLayout.GetMenuBackToGameRect(10f, 20f), 20f, 76f, 440f, 42f);
        Expect(SettingsModalLayout.GetMenuOptionsRect(10f, 20f), 20f, 130f, 214f, 40f);
        Expect(SettingsModalLayout.GetMenuAudioRect(10f, 20f), 246f, 130f, 214f, 40f);
        Expect(SettingsModalLayout.GetMenuControlsRect(10f, 20f), 20f, 182f, 214f, 40f);
        Expect(SettingsModalLayout.GetMenuLanguageRect(10f, 20f), 246f, 182f, 214f, 40f);
        Expect(SettingsModalLayout.GetMenuModsRect(10f, 20f), 20f, 234f, 440f, 40f);
        Expect(SettingsModalLayout.GetMenuReturnToTitleRect(10f, 20f), 20f, 288f, 440f, 42f);
        Expect(SettingsModalLayout.GetOptionButtonRect(10f, 20f, 3, 1), 344f, 186f, 310f, 36f);
        Expect(SettingsModalLayout.GetDoneButtonRect(10f, 20f, 660f, SettingsPage.Options), 210f, 464f, 260f, 40f);
        Expect(SettingsModalLayout.GetDisplayOptionRect(10f, 20f, 13), 344f, 300f, 310f, 36f);
        Expect(SettingsModalLayout.GetDoneButtonRect(10f, 20f, 660f, SettingsPage.Controls), 210f, 512f, 260f, 40f);
        Expect(SettingsModalLayout.GetDoneButtonRect(10f, 20f, 880f, SettingsPage.Mods), 320f, 476f, 260f, 40f);
        // The last row is a server's Account (ADR-127) and Sign out, or Save and Quit under the door of an own world (ADR-203).
        SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720).Should().Be((410f, 171f, 460f, 378f));
        SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720, isOwnWorld: true).Should().Be((410f, 171f, 460f, 378f));
        Expect(SettingsModalLayout.GetMenuLanRect(10f, 20f), 20f, 288f, 440f, 42f);
        Expect(SettingsModalLayout.GetMenuSaveAndQuitRect(10f, 20f), 20f, 340f, 440f, 42f);
        Expect(SettingsModalLayout.GetMenuAccountRect(10f, 20f), 20f, 340f, 214f, 42f);
        Expect(SettingsModalLayout.GetMenuSignOutRect(10f, 20f), 246f, 340f, 214f, 42f);
        SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720).Should().Be((310f, 110f, 660f, 500f));
        SettingsModalLayout.Frame(SettingsPage.Audio, 1280, 720).Should().Be((310f, 205f, 660f, 310f));
        SettingsModalLayout.Frame(SettingsPage.Controls, 1280, 720).Should().Be((200f, 86f, 880f, 548f));
        SettingsModalLayout.Frame(SettingsPage.Mods, 1280, 720).Should().Be((200f, 105f, 880f, 510f));
    }

    [Fact]
    public void ForgeAnvilLayout_At720By520_IsPinned()
    {
        Expect(ForgeAnvilLayout.GetListCardRect(10f, 20f), 26f, 102f, 208f, 422f);
        Expect(ForgeAnvilLayout.GetDetailCardRect(10f, 20f), 242f, 102f, 472f, 422f);
        Expect(ForgeAnvilLayout.GetStageRect(10f, 20f), 254f, 110f, 240f, 210f);
        Expect(ForgeAnvilLayout.GetGearCellRect(10f, 20f, 0), 32f, 110f, 44f, 44f);
        Expect(ForgeAnvilLayout.GetForgeButtonRect(10f, 20f), 502f, 484f, 200f, 32f);
        Expect(EnhanceLayout.GetOddsBarRect(10f, 20f), 254f, 328f, 448f, 8f);
    }

    [Fact]
    public void InventoryModalLayout_At1280x720_IsOneWindowOfTheDecidedSize()
    {
        PlayerModalLayout layout = InventoryModalLayout.Compute(1280, 720, showCreativeCatalog: false);

        Expect(new RectangleF(layout.Ox, layout.Oy, layout.PanelW, layout.PanelH), 356f, 102f, 568f, 516f);
        Expect(InventoryModalLayout.GetPaperDollRect(in layout), 432f, 148f, 116f, 176f);
        Expect(InventoryModalLayout.GetSummaryCardRect(in layout), 612f, 148f, 296f, 176f);
        Expect(InventoryModalLayout.GetSlotRect(in layout, 0), 372f, 546f, 56f, 56f);
    }

    private static void Expect(RectangleF actual, float x, float y, float width, float height)
    {
        actual.X.Should().BeApproximately(x, 0.01f);
        actual.Y.Should().BeApproximately(y, 0.01f);
        actual.Width.Should().BeApproximately(width, 0.01f);
        actual.Height.Should().BeApproximately(height, 0.01f);
    }
}
