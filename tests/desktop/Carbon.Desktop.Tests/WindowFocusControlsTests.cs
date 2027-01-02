// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.World.Economy.Trading;
using Carbon.App.Hud.Common;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Crafting.Enchanting;
using Carbon.App.Hud.Crafting.Enhancing;
using Carbon.App.Hud.Crafting.Forge;
using Carbon.App.Hud.Crafting.Gems;
using Carbon.App.Hud.Economy.Stations;
using Carbon.App.Hud.Economy.Trade;
using Carbon.App.Hud.Elements;
using Carbon.App.Ui.Controls;
using Carbon.App.Ui.Fonts;
using Carbon.App.VectorArt;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The keyboard is offered exactly the controls the forge and trade windows draw and enable, from the rectangles a click
/// is tested against.
/// </summary>
public sealed class WindowFocusControlsTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly SubstituteWorldSession _world = new();
    private readonly SyncedItemCatalog _items = new();
    private readonly HudState _state = new();
    private readonly UiScaleState _ui = new(() => null);
    private readonly HudOverlay _hud;

    public WindowFocusControlsTests()
    {
        _world.Inner.Items.Returns(_items);
        _world.Inner.LocalPlayerGold.Returns(1_000_000L);
        _world.Inner.IsNearForgeStation(Arg.Any<float>()).Returns(true);
        _hud = new HudOverlay(_world, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources, PlayerFiles.InMemory()), Substitute.For<IVectorArtLibrary>(), _state, _ui);
    }

    public void Dispose()
    {
        _hud.Dispose();
        _ui.Dispose();
        ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void CombineTab_OffersWhatTheBagHoldsAndOnlyTheButtonsThatCanRun()
    {
        this.OpenForge(tab: 3);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        List<RectangleF> always = [.. Tabs(ox, oy), ForgeAnvilLayout.GetCloseButtonRect(ox, oy), .. Switch(ox, oy)];

        this.ForgeControls().Should().BeEquivalentTo(always, "no gem is carried");

        _world.Inventory[0] = new ItemSlot(_items.Rules.Gems.ItemOf(Gem.Of(GemKind.Ruby, 1)), 2);
        always.Add(CombineLayout.KindRect(ox, oy, 0));
        always.Add(CombineLayout.LevelRect(ox, oy, 0));

        this.ForgeControls().Should().BeEquivalentTo(always, "two gems are too few and no rough gem is carried");

        _world.Inventory[0] = new ItemSlot(_items.Rules.Gems.ItemOf(Gem.Of(GemKind.Ruby, 1)), 3);
        _world.Inventory[1] = new ItemSlot(_items.Rules.Gems.RoughGemItemId, 1);

        this.ForgeControls().Should().BeEquivalentTo(
            always.Append(CombineLayout.OneRect(ox, oy)).Append(CombineLayout.AllRect(ox, oy)).Append(CombineLayout.CutRect(ox, oy, 1)));
    }

    [Fact]
    public void CombineTab_OffersNoCombinationForAGemOfTheTopLevel()
    {
        _world.Inventory[0] = new ItemSlot(_items.Rules.Gems.ItemOf(Gem.Of(GemKind.Ruby, Gem.Levels)), 50);
        this.OpenForge(tab: 3);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);

        List<RectangleF> controls = [.. this.ForgeControls()];

        controls.Should().Contain(CombineLayout.LevelRect(ox, oy, 0));
        controls.Should().NotContain(CombineLayout.OneRect(ox, oy)).And.NotContain(CombineLayout.AllRect(ox, oy));
    }

    [Fact]
    public void SocketTab_LeadsToTheCombineTabWithTheGemItShows()
    {
        uint piece = (uint)Enumerable.Range(1, 2000).First(i => _items.Rules.Gems.GetSocketCount((uint)i) == 1);
        _world.Inventory[0] = new ItemSlot(piece, 1, Sockets: default(ItemSockets).DrillNext());
        _world.Inventory[1] = new ItemSlot(_items.Rules.Gems.ItemOf(Gem.Of(GemKind.Pearl, 2)), 1);
        this.OpenForge(tab: 2);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        RectangleF open = SocketLayout.ShelfOpenRect(ox, oy, new ShelfShape(1, 1));
        WindowInput press = new(new Vector2(open.X + (open.Width * 0.5f), open.Y + (open.Height * 0.5f)), Width, Height);

        _ = _hud.ForgeWindow.HandlePointer(in press);

        _hud.ForgeWindow.Widget.Tab.Should().Be(ForgeTab.Combine);
        this.ForgeControls().Should().Contain(CombineLayout.LevelRect(ox, oy, 0));
    }

    [Fact]
    public void EnchantTab_OffersItsLinesAndTheActionOnlyWhileItCanRun()
    {
        ItemEnchantments two = new(0x0102_0101UL, 2);
        _world.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1, Enchantments: two);
        this.OpenForge(tab: 1);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        List<RectangleF> always =
        [
            .. Tabs(ox, oy),
            ForgeAnvilLayout.GetGearCellRect(ox, oy, 0),
            EnchantingLayout.LineRect(ox, oy, 0),
            EnchantingLayout.LineRect(ox, oy, 1),
            .. Enumerable.Range(0, EnchantingLayout.ChoiceCount).Select(i => EnchantingLayout.ChoiceRect(ox, oy, i)),
            ForgeAnvilLayout.GetCloseButtonRect(ox, oy),
            .. Switch(ox, oy),
        ];

        this.ForgeControls().Should().BeEquivalentTo(always, "no scroll is carried, so the action button is off");

        _world.Inventory[10] = new ItemSlot(_items.Rules.Enchantments.Scrolls.GetScrollItemId(ScrollGrade.Minor), 1);
        this.ForgeControls().Should().BeEquivalentTo(always.Append(ForgeAnvilLayout.GetForgeButtonRect(ox, oy)));
        this.ForgeControls().Should().ContainInOrder([EnchantingLayout.ChoiceRect(ox, oy, 0), EnchantingLayout.LineRect(ox, oy, 0)], "the scrolls stand above the lines");
    }

    [Fact]
    public void EnhanceTab_OffersNoScrollAndTheCarriedScrollOfARiskyStep()
    {
        EnhancementTable table = _items.Rules.Enhancement;
        ItemSlot sword = new(StarterGameCatalog.IronSword, 1, UpgradeLevel: table.DestroyMinLevel);
        ItemEnhancementRules.TryGetStep(_items.Rules, in sword, out EnhancementStep? step).Should().BeTrue();
        int choice = Enumerable.Range(0, table.Protections.Length).First(i => table.Protections[i].AppliesTo(step!));
        _world.Inventory[0] = sword;
        _world.Inventory[10] = new ItemSlot(table.Protections[choice].ItemId, 1);
        this.OpenForge(tab: 0);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        List<RectangleF> expected =
        [
            .. Tabs(ox, oy),
            ForgeAnvilLayout.GetGearCellRect(ox, oy, 0),
            EnhanceLayout.GetProtectionRect(ox, oy, -1, table.Protections.Length),
            EnhanceLayout.GetProtectionRect(ox, oy, choice, table.Protections.Length),
            .. Enumerable.Range(0, AttemptChoice.Counts.Length).Select(i => ForgeAnvilLayout.GetAttemptRect(ox, oy, i)),
            ForgeAnvilLayout.GetCloseButtonRect(ox, oy),
            .. Switch(ox, oy),
        ];

        this.ForgeControls().Should().BeEquivalentTo(expected, "the materials are missing, so the forge button is off");
    }

    [Fact]
    public void GemTab_OffersItsSocketsItsGemsAndTheActionOnlyWhenItCanBeTaken()
    {
        uint piece = (uint)Enumerable.Range(1, 2000).First(i => _items.Rules.Gems.GetSocketCount((uint)i) == 1);
        _world.Inventory[0] = new ItemSlot(piece, 1) { Sockets = default(ItemSockets).DrillNext() };
        this.OpenForge(tab: 2);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        List<RectangleF> always =
        [
            .. Tabs(ox, oy),
            ForgeAnvilLayout.GetGearCellRect(ox, oy, 0),
            SocketLayout.SocketRect(ox, oy, 0, 1),
            ForgeAnvilLayout.GetCloseButtonRect(ox, oy),
            .. Switch(ox, oy),
        ];

        this.ForgeControls().Should().BeEquivalentTo(
            always.Append(SocketLayout.ShelfOpenRect(ox, oy, default)), "the bag holds no gem, so the shelf is empty and the button off");

        _world.Inventory[1] = new ItemSlot(_items.Rules.Gems.ItemOf(Gem.Of(GemKind.Pearl, 2)), 1);

        this.ForgeControls().Should().BeEquivalentTo(
            always.Append(SocketLayout.KindRect(ox, oy, 0))
                .Append(SocketLayout.LevelRect(ox, oy, new ShelfShape(1, 1), 0))
                .Append(SocketLayout.ShelfOpenRect(ox, oy, new ShelfShape(1, 1)))
                .Append(ForgeAnvilLayout.GetForgeButtonRect(ox, oy)));
    }

    [Fact]
    public void GearList_OffersItsFilledRowsOnly()
    {
        this.OpenForge(tab: 0);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);

        this.ForgeControls().Should().BeEquivalentTo([.. Tabs(ox, oy), ForgeAnvilLayout.GetCloseButtonRect(ox, oy), .. Switch(ox, oy)], "an empty forge draws no row");

        for (int i = 0; i <= ForgeAnvilLayout.GearRows * ForgeAnvilLayout.GearColumns; i++)
        {
            _world.Inventory[i] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        }

        this.ForgeControls().Should().Contain(ForgeAnvilLayout.GetGearCellRect(ox, oy, (ForgeAnvilLayout.GearRows * ForgeAnvilLayout.GearColumns) - 1))
            .And.NotContain(ForgeAnvilLayout.GetGearCellRect(ox, oy, ForgeAnvilLayout.GearRows * ForgeAnvilLayout.GearColumns), "a hidden row cannot take the focus");
    }

    [Fact]
    public void TradeWindow_OffersRepairAndEnhanceOnlyWhereTheTraderShowsThem()
    {
        this.OpenTrade(Trader(TraderKind.General, canRepair: false));
        TradeModalLayout layout = TradeModalLayout.For(Width, Height, 2, 0);

        this.TradeControls().Should().NotContain([layout.Repair(true), layout.Repair(false)]);

        this.OpenTrade(Trader(TraderKind.Blacksmith, canRepair: true));
        this.TradeControls().Should().Contain([layout.Repair(true), layout.Repair(false)]);

        this.OpenTrade(Trader(TraderKind.ScrollMerchant, canRepair: false));
        this.TradeControls().Should().Contain(layout.Repair(false)).And.NotContain(layout.Repair(true));
    }

    [Fact]
    public void TradeWindow_OffersNoRowCellOrButtonThatIsOff()
    {
        TraderView trader = Trader(TraderKind.General, canRepair: false);
        _world.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1); // the trader buys it
        _world.Inventory[1] = new ItemSlot(StarterGameCatalog.StonePickaxe, 1); // the trader does not
        this.OpenTrade(trader);
        TradeModalLayout layout = TradeModalLayout.For(Width, Height, 2, 0);
        List<RectangleF> empty =
        [
            layout.StockRow(0), // the second row is sold out
            layout.BagCell(0),
            layout.Materials,
            layout.Close,
        ];

        this.TradeControls().Should().BeEquivalentTo(empty);

        _hud.TradeWindow.Basket.Cart.AddFromStock(0, trader, 1).Should().BeTrue();
        RectangleF row = layout.StockRow(0);
        RectangleF stepper = TradeModalLayout.StockStepper(in row);
        this.TradeControls().Should().BeEquivalentTo(empty.Concat(
        [
            UiStepper.MinusRect(in stepper),
            UiStepper.PlusRect(in stepper, hasMax: false),
            layout.ClearBuy,
            layout.Buy,
        ]));
    }

    private static IEnumerable<RectangleF> Tabs(float ox, float oy) =>
        Enumerable.Range(0, ForgeAnvilLayout.TabCount).Select(tab => ForgeAnvilLayout.GetTabRect(ox, oy, tab));

    private static TraderView Trader(TraderKind kind, bool canRepair) => TraderViews.Of(
        1UL, kind, 0L, DateTimeOffset.MaxValue,
        [(ushort)StarterGameCatalog.IronSword, (ushort)StarterGameCatalog.StonePickaxe], [10, 10], [2, 0],
        [(ushort)StarterGameCatalog.IronSword], [5], canRepair: canRepair);

    private void OpenForge(int tab)
    {
        _hud.State.Windows.Open(_hud.ForgeWindow);
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        RectangleF rect = ForgeAnvilLayout.GetTabRect(ox, oy, tab);
        Vector2 at = new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
        WindowInput press = new(at, Width, Height);
        _hud.ForgeWindow.HandlePointer(in press).Should().BeTrue();
    }

    private void OpenTrade(TraderView trader)
    {
        _hud.State.Windows.Close(_hud.ForgeWindow);
        _hud.TradeWindow.Show(trader);
    }

    // The anvil in reach serves crafting and the forge; no repair station stands here.
    private static IEnumerable<RectangleF> Switch(float ox, float oy)
    {
        RectangleF window = ForgeAnvilLayout.GetWindowRect(ox, oy);
        return [StationSwitchLayout.Button(in window, 0, 2), StationSwitchLayout.Button(in window, 1, 2)];
    }

    private IEnumerable<RectangleF> ForgeControls() => this.Controls(_hud.ForgeWindow);

    private IEnumerable<RectangleF> TradeControls() => this.Controls(_hud.TradeWindow);

    private List<RectangleF> Controls(InGameWindow window)
    {
        FocusTargets targets = new();
        window.CollectFocus(targets, Width, Height);
        return [.. Enumerable.Range(0, targets.Count).Select(i => targets[i])];
    }
}
