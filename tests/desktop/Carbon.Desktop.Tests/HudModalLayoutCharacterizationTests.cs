// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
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
    public void CraftingModalLayout_At720pAnd1080p_IsPinned()
    {
        PlayerModalLayout small = PlayerModalTabs.ComputeCraftingLayout(1280, 720);
        PlayerModalLayout large = PlayerModalTabs.ComputeCraftingLayout(1920, 1080);

        Expect(CraftingModalLayout.GetFilterTabRect(in small, 0), 334f, 148f, 82f, 28f);
        Expect(CraftingModalLayout.GetFilterTabRect(in small, 1), 420f, 148f, 82f, 28f);
        Expect(CraftingModalLayout.GetFilterTabRect(in small, 2), 506f, 148f, 82f, 28f);
        Expect(CraftingModalLayout.GetFilterTabRect(in small, 3), 592f, 148f, 82f, 28f);
        Expect(CraftingModalLayout.GetFilterTabRect(in small, 4), 678f, 148f, 82f, 28f);
        Expect(CraftingModalLayout.GetFilterTabRect(in small, 5), 764f, 148f, 84f, 28f);
        Expect(CraftingModalLayout.GetCraftableFilterRect(in small), 856f, 148f, 90f, 28f);
        Expect(CraftingModalLayout.GetLeftPaneRect(in small), 334f, 184f, 266f, 410f);
        Expect(CraftingModalLayout.GetRightPaneRect(in small), 610f, 184f, 336f, 410f);
        Expect(CraftingModalLayout.GetShowcaseCardRect(in small), 622f, 196f, 312f, 74f);
        Expect(CraftingModalLayout.GetOutputIconRect(in small), 631f, 205f, 56f, 56f);
        Expect(CraftingModalLayout.GetStatStripRect(in small), 622f, 278f, 312f, 28f);
        Expect(CraftingModalLayout.GetScrollUpRect(in small), 574f, 226f, 18f, 22f);
        Expect(CraftingModalLayout.GetScrollDownRect(in small), 574f, 564f, 18f, 22f);
        Expect(CraftingModalLayout.GetSearchRect(in small), 342f, 192f, 250f, 28f);
        Expect(CraftingModalLayout.GetReasonRect(in small), 622f, 520f, 312f, 20f);
        Expect(CraftingModalLayout.GetMinusRect(in small), 622f, 544f, 34f, 38f);
        Expect(CraftingModalLayout.GetQuantityRect(in small), 660f, 544f, 40f, 38f);
        Expect(CraftingModalLayout.GetPlusRect(in small), 704f, 544f, 34f, 38f);
        Expect(CraftingModalLayout.GetMaxRect(in small), 742f, 544f, 64f, 38f);
        Expect(CraftingModalLayout.GetCraftButtonRect(in small), 814f, 544f, 120f, 38f);
        Expect(CraftingModalLayout.GetRecipeRowRect(in small, 0), 342f, 226f, 226f, 48f);
        Expect(CraftingModalLayout.GetRecipeRowRect(in small, 6), 342f, 538f, 226f, 48f);
        Expect(CraftingModalLayout.GetIngredientRect(in small, 0, 3), 622f, 338f, 312f, 38f);
        Expect(CraftingModalLayout.GetIngredientRect(in small, 5, 6), 622f, 488f, 312f, 24f);
        Expect(CraftingModalLayout.GetFilterTabRect(in large, 0), 654f, 328f, 82f, 28f);
        Expect(CraftingModalLayout.GetFilterTabRect(in large, 1), 740f, 328f, 82f, 28f);
        Expect(CraftingModalLayout.GetFilterTabRect(in large, 2), 826f, 328f, 82f, 28f);
        Expect(CraftingModalLayout.GetFilterTabRect(in large, 3), 912f, 328f, 82f, 28f);
        Expect(CraftingModalLayout.GetFilterTabRect(in large, 4), 998f, 328f, 82f, 28f);
        Expect(CraftingModalLayout.GetFilterTabRect(in large, 5), 1084f, 328f, 84f, 28f);
        Expect(CraftingModalLayout.GetCraftableFilterRect(in large), 1176f, 328f, 90f, 28f);
        Expect(CraftingModalLayout.GetLeftPaneRect(in large), 654f, 364f, 266f, 410f);
        Expect(CraftingModalLayout.GetRightPaneRect(in large), 930f, 364f, 336f, 410f);
        Expect(CraftingModalLayout.GetShowcaseCardRect(in large), 942f, 376f, 312f, 74f);
        Expect(CraftingModalLayout.GetOutputIconRect(in large), 951f, 385f, 56f, 56f);
        Expect(CraftingModalLayout.GetStatStripRect(in large), 942f, 458f, 312f, 28f);
        Expect(CraftingModalLayout.GetScrollUpRect(in large), 894f, 406f, 18f, 22f);
        Expect(CraftingModalLayout.GetScrollDownRect(in large), 894f, 744f, 18f, 22f);
        Expect(CraftingModalLayout.GetSearchRect(in large), 662f, 372f, 250f, 28f);
        Expect(CraftingModalLayout.GetReasonRect(in large), 942f, 700f, 312f, 20f);
        Expect(CraftingModalLayout.GetMinusRect(in large), 942f, 724f, 34f, 38f);
        Expect(CraftingModalLayout.GetQuantityRect(in large), 980f, 724f, 40f, 38f);
        Expect(CraftingModalLayout.GetPlusRect(in large), 1024f, 724f, 34f, 38f);
        Expect(CraftingModalLayout.GetMaxRect(in large), 1062f, 724f, 64f, 38f);
        Expect(CraftingModalLayout.GetCraftButtonRect(in large), 1134f, 724f, 120f, 38f);
        Expect(CraftingModalLayout.GetRecipeRowRect(in large, 0), 662f, 406f, 226f, 48f);
        Expect(CraftingModalLayout.GetRecipeRowRect(in large, 6), 662f, 718f, 226f, 48f);
        Expect(CraftingModalLayout.GetIngredientRect(in large, 0, 3), 942f, 518f, 312f, 38f);
        Expect(CraftingModalLayout.GetIngredientRect(in large, 5, 6), 942f, 668f, 312f, 24f);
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
        Expect(SettingsModalLayout.GetOptionButtonRect(10f, 20f, 3, 1), 344f, 186f, 310f, 36f);
        Expect(SettingsModalLayout.GetDoneButtonRect(10f, 20f, 660f, SettingsPage.Options), 210f, 394f, 260f, 40f);
        Expect(SettingsModalLayout.GetDisplayOptionRect(10f, 20f, 13), 344f, 306f, 310f, 36f);
        Expect(SettingsModalLayout.GetDoneButtonRect(10f, 20f, 660f, SettingsPage.Controls), 210f, 512f, 260f, 40f);
        Expect(SettingsModalLayout.GetDoneButtonRect(10f, 20f, 880f, SettingsPage.Mods), 320f, 476f, 260f, 40f);
        // A server's menu has one row more, for Account (ADR-127) and Sign out; the single player menu keeps the old frame.
        SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720).Should().Be((410f, 166f, 460f, 388f));
        SettingsModalLayout.Frame(SettingsPage.Menu, 1280, 720, isSingleplayer: true).Should().Be((410f, 192f, 460f, 336f));
        Expect(SettingsModalLayout.GetMenuAccountRect(10f, 20f), 20f, 340f, 214f, 42f);
        Expect(SettingsModalLayout.GetMenuSignOutRect(10f, 20f), 246f, 340f, 214f, 42f);
        SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720).Should().Be((310f, 145f, 660f, 430f));
        SettingsModalLayout.Frame(SettingsPage.Audio, 1280, 720).Should().Be((310f, 205f, 660f, 310f));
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
