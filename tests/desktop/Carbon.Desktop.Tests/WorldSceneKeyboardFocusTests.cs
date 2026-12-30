// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Storage;
using Carbon.Desktop.Hud.Trade;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Input;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Tab and Enter through the running world scene and each window's own controller, with the pointer resting outside the
/// window: the click Enter makes is pressed and released on the focused control, and no item moves on its own.
/// </summary>
public sealed partial class WorldGameplaySceneInputTests
{
    private const int MaxControls = 64;
    private static readonly Vector2 s_outside = new(3f, 3f);

    [Fact]
    public void Enter_InInventory_NeverDropsOrMovesAStack()
    {
        _fake.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        this.Move(s_outside);
        this.Press(Key.E);

        this.EnterOnEveryControl(Key.E, () => _scene.HudRenderer!.PlayerWindow.IsOpen && _scene.HudRenderer!.PlayerWindow.ActiveTab == PlayerModalTab.Inventory);

        _session.Bag.DidNotReceiveWithAnyArgs().TryDropInventoryItem(default, default);
        _session.Bag.DidNotReceiveWithAnyArgs().TryMoveInventorySlot(default, default);
        _session.Bag.DidNotReceiveWithAnyArgs().TryQuickMoveInventorySlot(default);
        _scene.HudRenderer!.InventoryTab.CarriedSlot.Should().Be(-1);
    }

    [Fact]
    public void Enter_InAChest_OnlyItsButtonsMoveItems()
    {
        ItemSlot[] slots = new ItemSlot[27];
        slots[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        _fake.Inventory[0] = slots[0];
        _session.Items.Returns(new SyncedItemCatalog());
        _session.Storage.Active.Returns(new ChestView((int)(_player.X / _world.TileSize), (int)(_player.Y / _world.TileSize), 27, slots));
        this.Move(s_outside);
        this.Frame();

        this.EnterOnEveryControl(null, () => _scene.HudRenderer!.ChestWindow.Content is not null);

        _session.Storage.DidNotReceiveWithAnyArgs().TryPut(default, default, default, default);
        _session.Storage.Received().TryTake(0, ushort.MaxValue, 0, (ushort)StarterGameCatalog.IronSword);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 5)]
    public void RightClick_OnAChestStack_TakesOneOrHalf(bool shift, int quantity)
    {
        ItemSlot[] slots = new ItemSlot[27];
        slots[0] = new ItemSlot(StarterGameCatalog.IronSword, 9);
        _session.Storage.Active.Returns(new ChestView((int)(_player.X / _world.TileSize), (int)(_player.Y / _world.TileSize), 27, slots));
        _session.Items.Returns(new SyncedItemCatalog());
        this.Frame();
        RectangleF cell = ChestLayout.For(1280, 720, 27).SlotRect(0);
        Vector2 at = new(cell.X + (cell.Width * 0.5f), cell.Y + (cell.Height * 0.5f));
        this.Move(at);
        if (shift)
        {
            bool[] held = new bool[512];
            held[(int)Key.ShiftLeft] = true;
            _keyboard = new KeyboardSnapshot(held, held);
        }

        bool[] down = new bool[8];
        down[(int)MouseButton.Right] = true;
        _mouse = new MouseSnapshot(at, at, Vector2.Zero, down, new bool[8]);
        this.Frame();

        _session.Storage.Received(1).TryTake(0, ushort.MaxValue, (ushort)quantity, (ushort)StarterGameCatalog.IronSword);
    }

    [Fact]
    public void Enter_InAFurnace_MovesNothing()
    {
        _fake.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        this.Move(s_outside);
        int x = (int)MathF.Floor(_player.X / _world.TileSize);
        int y = (int)MathF.Floor(_player.Y / _world.TileSize);
        _session.Smelting.Active.Returns(new FurnaceView(x, y, 1, 1, 1, 1, 1, 1, 0, 0, 0f, 0f, false, DateTimeOffset.UnixEpoch));
        this.Frame();
        _scene.HudRenderer!.FurnaceWindow.Content.Should().NotBeNull();

        this.EnterOnEveryControl(null, () => _scene.HudRenderer!.FurnaceWindow.Content is not null);

        _session.Smelting.DidNotReceiveWithAnyArgs().TryPut(default, default, default, default);
        _session.Smelting.DidNotReceiveWithAnyArgs().TryTake(default, default);
    }

    [Fact]
    public void Enter_OnATradeBagCell_StagesTheSaleAndSendsNothing()
    {
        this.OpenTrade(filled: 1);
        this.TabToBagCell(0);

        this.PressAndSettle(Key.Enter);

        _scene.HudRenderer!.TradeWindow.Basket.Sale.Lines.Should().ContainSingle();
        _session.Trading.ReceivedCalls().Should().NotContain(call =>
            call.GetMethodInfo().Name.StartsWith("TrySell", StringComparison.Ordinal) || call.GetMethodInfo().Name.StartsWith("TryBuy", StringComparison.Ordinal));
    }

    [Fact]
    public void Enter_AfterAnotherCellTookTheFocusedPlace_PressesNothing()
    {
        this.OpenTrade(filled: 2);
        this.TabToBagCell(1);

        _fake.Inventory[0] = ItemSlot.Empty;
        this.PressAndSettle(Key.Enter);

        _scene.HudRenderer!.TradeWindow.Basket.Sale.Lines.Should().BeEmpty("the ring was on a cell that is no longer in its place");
        _scene.HudRenderer!.Input.FocusedRect.Should().BeNull();
    }

    [Fact]
    public void Enter_InSocial_PressesTheFocusedTab()
    {
        this.Move(s_outside);
        this.Press(Key.O);
        this.Press(Key.Tab);
        this.Press(Key.Tab);
        this.Press(Key.Tab); // close, Friends, then Guild

        this.PressAndSettle(Key.Enter);

        _scene.HudRenderer!.SocialWindow.State.ActiveTab.Should().Be(SocialTab.Guild);
        _scene.HudRenderer!.SocialWindow.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void DropDialog_OpeningUnderAFocusedControl_TakesTheFocusAway()
    {
        _fake.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        this.Press(Key.E);
        this.Press(Key.Tab);
        this.Press(Key.Tab);
        this.Press(Key.Tab);
        _scene.HudRenderer!.Input.FocusedRect.Should().NotBeNull();
        ItemSlot sword = _fake.Inventory[0];
        _scene.HudRenderer.InventoryTab.Question.OpenConfirmDrop(0, in sword, 1);

        this.PressAndSettle(Key.Enter);

        _scene.HudRenderer.Input.FocusedRect.Should().BeNull();
        _scene.HudRenderer.InventoryTab.Question.IsOpen.Should().BeTrue();
        _session.Bag.DidNotReceiveWithAnyArgs().TryDropInventoryItem(default, default);
    }

    private void PressAndSettle(Key key)
    {
        this.Press(key);
        this.Frame();
        this.Frame();
    }

    // Focuses each control in turn and presses it; a window that closes is opened again where a key can do it.
    private void EnterOnEveryControl(Key? reopen, Func<bool> isOpen)
    {
        for (int i = 0; i < MaxControls; i++)
        {
            if (!isOpen())
            {
                if (reopen is not { } key)
                {
                    return;
                }

                this.Press(key);
            }

            for (int tab = 0; tab <= i; tab++)
            {
                this.Press(Key.Tab);
            }

            this.PressAndSettle(Key.Enter);
        }
    }

    private void OpenTrade(int filled)
    {
        for (int i = 0; i < filled; i++)
        {
            _fake.Inventory[i] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        }

        this.Move(s_outside);
        _session.RemoteEntities.Returns([Npc(1UL, 0, _player)]);
        _session.Trading.ActiveTrader.Returns(new TraderView(1UL, TraderKind.None, 0L, DateTimeOffset.UnixEpoch, [], [new TraderPriceWire { ItemId = (ushort)StarterGameCatalog.IronSword, UnitPrice = 5 }], CanRepair: false));
        this.Frame();
        _scene.HudRenderer!.TradeWindow.Content.Should().NotBeNull();
    }

    private void TabToBagCell(int bagSlot)
    {
        TradeModalLayout layout = TradeModalLayout.For(1280, 720, 0, 0);
        RectangleF cell = layout.BagCell(bagSlot);
        Vector2 centre = new(cell.X + (cell.Width * 0.5f), cell.Y + (cell.Height * 0.5f));
        for (int i = 0; i < MaxControls; i++)
        {
            this.Press(Key.Tab);
            if (_scene.HudRenderer!.Input.FocusedRect is { } focused && focused.Contains(centre))
            {
                return;
            }
        }

        throw new InvalidOperationException("Tab never reached the bag cell");
    }
}
