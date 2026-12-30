// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Inventory.Catalog;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The keyboard rings the buttons of the bag that are drawn on the page that shows, and all of them.</summary>
[Collection("GameText")]
public sealed class BagFocusTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly ILocalizer _previous = GameText.Current;
    private readonly WindowRecordStage _stage = new();

    public BagFocusTests()
    {
        GameText.Current = new KeyLocalizer();
        _stage.Hud.PlayerWindow.ActiveTab = PlayerModalTab.Inventory;
    }

    public void Dispose()
    {
        GameText.Current = _previous;
        _stage.Dispose();
    }

    [Fact]
    public void TheBagPage_RingsItsSignsInReadingOrderThenTheCross()
    {
        PlayerModalLayout layout = InventoryModalLayout.Compute(Width, Height, showCreativeCatalog: false);

        this.Rings(creative: false).Should().Equal(Buttons(in layout));
    }

    [Fact]
    public void TheSurvivalPageOfTheCatalogue_RingsTheSameButtons()
    {
        _stage.Hud.InventoryTab.Creative.ActiveCategory = CreativeCatalogCategory.SurvivalInventory;
        PlayerModalLayout layout = InventoryModalLayout.Compute(Width, Height, showCreativeCatalog: true);

        this.Rings(creative: true).Should().Equal(Buttons(in layout));
    }

    [Theory]
    [InlineData((byte)CreativeCatalogCategory.All)]
    [InlineData((byte)CreativeCatalogCategory.WeaponsAndTools)]
    public void ACataloguePage_RingsTheCloseCrossOnly(byte category)
    {
        _stage.Hud.InventoryTab.Creative.ActiveCategory = (CreativeCatalogCategory)category;
        PlayerModalLayout layout = InventoryModalLayout.Compute(Width, Height, showCreativeCatalog: true);

        List<RectangleF> rings = this.Rings(creative: true);

        rings.Should().Equal(Buttons(in layout)[^1]);
        Vector2 middle = WindowRecordStage.Middle(rings[0]);
        _stage.Hud.InventoryTab.HitCloseButton(middle, Width, Height).Should().BeTrue();
    }

    private static RectangleF[] Buttons(in PlayerModalLayout layout) =>
    [
        InventoryModalLayout.GetCharacterDetailsButtonRect(in layout),
        InventoryModalLayout.GetSkillsButtonRect(in layout),
        InventoryModalLayout.GetQuickStackButtonRect(in layout),
        InventoryModalLayout.GetSortButtonRect(in layout),
        UiWindowFrame.CloseRect(PlayerModalTabs.WindowRect(in layout), layout.Scale),
    ];

    private List<RectangleF> Rings(bool creative)
    {
        _stage.State.IsCreativeMode = creative;
        _stage.World.Inner.IsLocalPlayerCreative.Returns(creative);
        HudFocusTargets targets = new();
        _stage.Hud.InventoryTab.CollectFocus(targets, _stage.World, Width, Height);
        List<RectangleF> rings = [];
        for (int i = 0; i < targets.Count; i++)
        {
            rings.Add(targets[i]);
        }

        return rings;
    }
}
