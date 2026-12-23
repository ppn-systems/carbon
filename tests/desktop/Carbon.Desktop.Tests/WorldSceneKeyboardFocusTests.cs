// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Trade;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Graphics.Batching.Common;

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

        this.EnterOnEveryControl(Key.E, () => this.Hud.ShowPlayerModal && this.Hud.ActivePlayerTab == PlayerModalTab.Inventory);

        _session.DidNotReceiveWithAnyArgs().TryDropInventoryItem(default, default);
        _session.DidNotReceiveWithAnyArgs().TryMoveInventorySlot(default, default);
        _session.DidNotReceiveWithAnyArgs().TryQuickMoveInventorySlot(default);
        this.Hud.CarriedInventorySlot.Should().Be(-1);
    }

    [Fact]
    public void Enter_InAChest_MovesNothing()
    {
        ItemSlot[] slots = new ItemSlot[27];
        slots[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        _fake.Inventory[0] = slots[0];
        _session.Storage.Active.Returns(new ChestView((int)(_player.X / _world.TileSize), (int)(_player.Y / _world.TileSize), 27, slots));
        this.Move(s_outside);
        this.Frame();

        this.EnterOnEveryControl(null, () => this.Hud.Chest is not null);

        _session.Storage.DidNotReceiveWithAnyArgs().TryPut(default, default, default, default);
        _session.Storage.DidNotReceiveWithAnyArgs().TryTake(default, default, default, default);
    }

    [Fact]
    public void Enter_InAFurnace_MovesNothing()
    {
        _fake.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        this.Move(s_outside);
        this.OpenFurnace();

        this.EnterOnEveryControl(null, () => this.Hud.Furnace is not null);

        _session.Smelting.DidNotReceiveWithAnyArgs().TryPut(default, default, default, default);
        _session.Smelting.DidNotReceiveWithAnyArgs().TryTake(default, default);
    }

    [Fact]
    public void Enter_InTheGuildVault_MovesNothing()
    {
        ItemSlot[] slots = new ItemSlot[54];
        slots[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        _fake.Inventory[0] = slots[0];
        this.Move(s_outside);
        this.Hud.GuildVault = new GuildVaultContents(1, 54, 0L, 0L, 100L, 1, slots, []);

        this.EnterOnEveryControl(null, () => this.Hud.GuildVault is not null);

        _session.Social.Vault.DidNotReceiveWithAnyArgs().TryDeposit(default, default, default);
        _session.Social.Vault.DidNotReceiveWithAnyArgs().TryWithdraw(default, default, default);
        _session.Social.Vault.DidNotReceiveWithAnyArgs().TryDonate(default);
    }

    [Fact]
    public void Enter_OnATradeBagCell_StagesTheSaleAndSendsNothing()
    {
        this.OpenTrade(filled: 1);
        this.TabToBagCell(0);

        this.PressAndSettle(Key.Enter);

        this.Hud.TradeBasket.SellLines.Should().ContainSingle();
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

        this.Hud.TradeBasket.SellLines.Should().BeEmpty("the ring was on a cell that is no longer in its place");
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

        this.Hud.Social.ActiveTab.Should().Be(SocialTab.Guild);
        this.Hud.ShowSocialModal.Should().BeTrue();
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
        _scene.HudRenderer.InventoryDialog.OpenConfirmDrop(0, in sword, 1);

        this.PressAndSettle(Key.Enter);

        _scene.HudRenderer.Input.FocusedRect.Should().BeNull();
        _scene.HudRenderer.InventoryDialog.IsOpen.Should().BeTrue();
        _session.DidNotReceiveWithAnyArgs().TryDropInventoryItem(default, default);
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
        _session.Trading.ActiveTrader.Returns(new TraderView(1UL, TraderKind.None, 0L, DateTimeOffset.UnixEpoch, [], [], [], [], [(ushort)StarterGameCatalog.IronSword], [5], CanRepair: false));
        this.Frame();
        this.Hud.Trader.Should().NotBeNull();
    }

    private void TabToBagCell(int bagSlot)
    {
        TradeModalLayout layout = TradeModalLayout.BuildLayout(1280, 720, 0, 0);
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
