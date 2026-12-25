// Copyright (c) 2026 PPN Systems. All rights reserved.

using FluentAssertions;
using Xunit;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Trade;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.Hud.Settings;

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
        Expect(CraftingModalLayout.GetSearchRect(in small), 376f, 162f, 100f, 28f);
        Expect(CraftingModalLayout.GetListCardRect(in small), 296f, 198f, 300f, 426f);
        Expect(CraftingModalLayout.GetRightPaneRect(in small), 604f, 162f, 380f, 462f);
        Expect(CraftingModalLayout.GetOutputIconRect(in small), 616f, 174f, 56f, 56f);
        Expect(CraftingModalLayout.GetIngredientRect(in small, 0), 616f, 278f, 356f, 24f);
        Expect(CraftingModalLayout.GetStepperRect(in small), 616f, 552f, 144f, 28f);
        Expect(CraftingModalLayout.GetCraftButtonRect(in small), 832f, 584f, 140f, 32f);
    }

    [Fact]
    public void TradeModalLayout_ScrolledStock_MatchesThePreExtractionWidget()
    {
        TradeModalLayout layout = TradeModalLayout.BuildLayout(1280, 720, 12, 2);

        layout.Ox.Should().Be(260f);
        layout.Oy.Should().Be(34f);
        layout.TotalStock.Should().Be(12);
        layout.ScrollOffset.Should().Be(2);
        layout.VisibleStock.Should().Be(8);
        Expect(layout.CartCard, 276f, 490f, 396f, 148f);
        Expect(layout.SellCard, 682f, 490f, 322f, 148f);
        Expect(layout.CloseButton, 982f, 40f, 30f, 30f);
        Expect(layout.RepairButton, 772f, 642f, 112f, 28f);
        Expect(layout.EnhanceButton, 892f, 642f, 112f, 28f);
        Expect(layout.ScrollUpButton, 648f, 108f, 16f, 18f);
        Expect(layout.ScrollDownButton, 648f, 431f, 16f, 18f);
        Expect(layout.ScrollTrack, 653f, 130f, 6f, 297f);
        Expect(layout.ScrollThumb, 653f, 179.5f, 6f, 198f);
        layout.HasScrollbar.Should().BeTrue();
        Expect(layout.StockRow(0), 284f, 108f, 360f, 40f);
        Expect(layout.BagCell(7), 743f, 159f, 50f, 50f);
    }

    [Fact]
    public void TradeModalLayout_ShortStock_HasNoScrollbar()
    {
        TradeModalLayout layout = TradeModalLayout.BuildLayout(1280, 720, 5, 0);

        layout.Ox.Should().Be(260f);
        layout.Oy.Should().Be(34f);
        layout.TotalStock.Should().Be(5);
        layout.ScrollOffset.Should().Be(0);
        layout.VisibleStock.Should().Be(5);
        Expect(layout.CartCard, 276f, 490f, 396f, 148f);
        Expect(layout.SellCard, 682f, 490f, 322f, 148f);
        Expect(layout.CloseButton, 982f, 40f, 30f, 30f);
        Expect(layout.RepairButton, 772f, 642f, 112f, 28f);
        Expect(layout.EnhanceButton, 892f, 642f, 112f, 28f);
        Expect(layout.ScrollUpButton, 648f, 108f, 16f, 18f);
        Expect(layout.ScrollDownButton, 648f, 431f, 16f, 18f);
        Expect(layout.ScrollTrack, 653f, 130f, 6f, 297f);
        Expect(layout.ScrollThumb, 653f, 130f, 6f, 475.2f);
        layout.HasScrollbar.Should().BeFalse();
        Expect(layout.StockRow(0), 284f, 108f, 360f, 40f);
        Expect(layout.BagCell(7), 743f, 159f, 50f, 50f);
    }

    [Fact]
    public void TradeModalLayout_ScrollPastTheEnd_ClampsToTheLastPage()
    {
        TradeModalLayout layout = TradeModalLayout.BuildLayout(1280, 720, 20, 99);

        layout.Ox.Should().Be(260f);
        layout.Oy.Should().Be(34f);
        layout.TotalStock.Should().Be(20);
        layout.ScrollOffset.Should().Be(12);
        layout.VisibleStock.Should().Be(8);
        Expect(layout.CartCard, 276f, 490f, 396f, 148f);
        Expect(layout.SellCard, 682f, 490f, 322f, 148f);
        Expect(layout.CloseButton, 982f, 40f, 30f, 30f);
        Expect(layout.RepairButton, 772f, 642f, 112f, 28f);
        Expect(layout.EnhanceButton, 892f, 642f, 112f, 28f);
        Expect(layout.ScrollUpButton, 648f, 108f, 16f, 18f);
        Expect(layout.ScrollDownButton, 648f, 431f, 16f, 18f);
        Expect(layout.ScrollTrack, 653f, 130f, 6f, 297f);
        Expect(layout.ScrollThumb, 653f, 308.2f, 6f, 118.8f);
        layout.HasScrollbar.Should().BeTrue();
        Expect(layout.StockRow(0), 284f, 108f, 360f, 40f);
        Expect(layout.BagCell(7), 743f, 159f, 50f, 50f);
    }

    [Fact]
    public void TradeModalLayout_LineControlsAndOrigin_MatchThePreExtractionWidget()
    {
        RectangleF card = new(100f, 200f, 396f, 148f);
        RectangleF line = new(108f, 251f, 380f, 23f);

        Expect(TradeModalLayout.LineRect(card, 1), 108f, 251f, 380f, 23f);
        Expect(TradeModalLayout.MinusRect(line), 358f, 253f, 20f, 19f);
        Expect(TradeModalLayout.PlusRect(line), 412f, 253f, 20f, 19f);
        Expect(TradeModalLayout.ActionRect(card), 396f, 316f, 90f, 24f);
        Expect(TradeModalLayout.ClearRect(card), 326f, 316f, 64f, 24f);
        TradeModalLayout.Origin(1280, 720).Should().Be((260f, 34f));
        TradeModalLayout.Origin(1280, 500).Should().Be((260f, 0f), "a short window pins the panel to the top");
    }

    [Fact]
    public void EnchantingLayout_StacksLinesAndScrollsInTheWorkCard()
    {
        Expect(EnchantingLayout.LineRect(10f, 20f, 3), 346f, 376f, 356f, 36f);
        Expect(EnchantingLayout.ChoiceRect(10f, 20f, 4), 554f, 422f, 44f, 44f);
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
        Expect(SettingsModalLayout.GetOptionButtonRect(10f, 20f, 3, 1), 348f, 238f, 312f, 44f);
        Expect(SettingsModalLayout.GetDoneButtonRect(10f, 20f, 660f, SettingsPage.Options), 210f, 446f, 260f, 40f);
        Expect(SettingsModalLayout.GetDisplayOptionRect(10f, 20f, 13), 348f, 352f, 312f, 40f);
        Expect(SettingsModalLayout.GetDoneButtonRect(10f, 20f, 660f, SettingsPage.Controls), 210f, 516f, 260f, 40f);
        Expect(SettingsModalLayout.GetDoneButtonRect(10f, 20f, 880f, SettingsPage.Mods), 320f, 476f, 260f, 40f);
        // A server's menu has one row more, for Account (ADR-127) and Sign out; the single player menu keeps the old frame.
        SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720).Should().Be((410f, 166f, 460f, 388f));
        SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720, isSingleplayer: true).Should().Be((410f, 192f, 460f, 336f));
        Expect(SettingsModalLayout.GetMenuAccountRect(10f, 20f), 20f, 340f, 214f, 42f);
        Expect(SettingsModalLayout.GetMenuSignOutRect(10f, 20f), 246f, 340f, 214f, 42f);
        SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720).Should().Be((310f, 119f, 660f, 482f));
        SettingsModalLayout.Frame(SettingsPage.Audio, 1280, 720).Should().Be((310f, 123f, 660f, 474f));
        SettingsModalLayout.Frame(SettingsPage.Controls, 1280, 720).Should().Be((200f, 86f, 880f, 548f));
        SettingsModalLayout.Frame(SettingsPage.Mods, 1280, 720).Should().Be((200f, 105f, 880f, 510f));
    }

    [Fact]
    public void ForgeAnvilLayout_At720By520_IsPinned()
    {
        Expect(ForgeAnvilLayout.GetListCardRect(10f, 20f), 26f, 102f, 300f, 422f);
        Expect(ForgeAnvilLayout.GetDetailCardRect(10f, 20f), 334f, 102f, 380f, 422f);
        Expect(ForgeAnvilLayout.GetStageRect(10f, 20f), 346f, 110f, 160f, 140f);
        Expect(ListRows.Of(ForgeAnvilLayout.GetListBounds(10f, 20f), 0), 30f, 110f, 282f, 44f);
        Expect(ForgeAnvilLayout.GetForgeButtonRect(10f, 20f), 502f, 484f, 200f, 32f);
        Expect(EnhanceLayout.GetOddsBarRect(10f, 20f), 346f, 262f, 356f, 8f);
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
