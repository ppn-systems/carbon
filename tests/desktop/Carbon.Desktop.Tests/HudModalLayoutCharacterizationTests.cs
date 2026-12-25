// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using FluentAssertions;
using Xunit;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Inventory;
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
        Expect(CraftingModalLayout.GetSearchRect(in small), 376f, 162f, 144f, 28f);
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
    public void EnchantingLayout_MatchesThePreExtractionPanel()
    {
        EnchantingLayout.PipCenter(10f, 20f, 2).Should().Be(new Vector2(498f, 132f));
        Expect(EnchantingLayout.ScrollSlotRect(10f, 20f), 450f, 152f, 48f, 48f);
        EnchantingLayout.CostAnchor(10f, 20f).Should().Be(new Vector2(510f, 166f));
        EnchantingLayout.ActionCoinAnchor(10f, 20f).Should().Be(new Vector2(576f, 444f));
        Expect(EnchantingLayout.LineRect(10f, 20f, 3), 320f, 292f, 336f, 22f);
        Expect(EnchantingLayout.ChoiceRect(10f, 20f, 4), 593.6f, 346f, 62.4f, 40f);
        Expect(EnchantingLayout.PipsRect(10f, 20f), 450f, 124f, 80f, 16f);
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
        // A server's menu has one row more, for Sign out; the single player menu keeps the old frame.
        SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720).Should().Be((410f, 166f, 460f, 388f));
        SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720, isSingleplayer: true).Should().Be((410f, 192f, 460f, 336f));
        Expect(SettingsModalLayout.GetMenuSignOutRect(10f, 20f), 20f, 340f, 440f, 42f);
        SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720).Should().Be((310f, 119f, 660f, 482f));
        SettingsModalLayout.Frame(SettingsPage.Audio, 1280, 720).Should().Be((310f, 123f, 660f, 474f));
        SettingsModalLayout.Frame(SettingsPage.Controls, 1280, 720).Should().Be((200f, 86f, 880f, 548f));
        SettingsModalLayout.Frame(SettingsPage.Mods, 1280, 720).Should().Be((200f, 105f, 880f, 510f));
    }

    [Fact]
    public void ForgeAnvilLayout_GearRow_StacksRowsUnderTheListHeader()
    {
        Expect(ForgeAnvilLayout.GetGearRowRect(10f, 20f, 0), 36f, 96f, 244f, 48f);
        Expect(ForgeAnvilLayout.GetGearRowRect(10f, 20f, 3), 36f, 252f, 244f, 48f);
    }

    [Fact]
    public void ForgeAnvilLayout_CardsAndDetailColumn_MatchThePreExtractionWidgetOffsets()
    {
        Expect(ForgeAnvilLayout.GetListCardRect(10f, 20f), 26f, 64f, 264f, 420f);
        Expect(ForgeAnvilLayout.GetDetailCardRect(10f, 20f), 300f, 64f, 378f, 420f);
        Expect(ForgeAnvilLayout.GetOutcomeBarRect(10f, 20f), 320f, 322f, 336f, 12f);
        Expect(ForgeAnvilLayout.GetForgeButtonRect(10f, 20f), 320f, 424f, 336f, 40f);
        Expect(ForgeAnvilLayout.GetProtectionRect(10f, 20f, 0, 2), 434f, 382f, 108f, 26f);
        ForgeAnvilLayout.GetGearIconCenter(10f, 20f, 3).Should().Be(new Vector2(58f, 276f));
    }

    [Fact]
    public void InventoryModalLayout_Wallet_MatchesThePreExtractionWidget()
    {
        InventoryModalLayout.GetWalletGeometry(PlayerModalTabs.ComputeCompactLayout(1280, 720)).Should().Be((new Vector2(604f, 194f), new Vector2(759f, 194f), 16f));
        InventoryModalLayout.GetWalletGeometry(PlayerModalTabs.ComputeCompactLayout(1920, 1080)).Should().Be((new Vector2(924f, 374f), new Vector2(1079f, 374f), 16f));
    }

    private static void Expect(RectangleF actual, float x, float y, float width, float height)
    {
        actual.X.Should().BeApproximately(x, 0.01f);
        actual.Y.Should().BeApproximately(y, 0.01f);
        actual.Width.Should().BeApproximately(width, 0.01f);
        actual.Height.Should().BeApproximately(height, 0.01f);
    }
}
