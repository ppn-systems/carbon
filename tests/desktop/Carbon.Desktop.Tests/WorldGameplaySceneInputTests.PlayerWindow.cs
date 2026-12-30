// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Graphics.Windowing.Input;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The player window's mouse, keys and typed letters, as the world scene hands them over.</summary>
public sealed partial class WorldGameplaySceneInputTests
{
    private const int FirstSlot = 0;
    private const int SecondSlot = 1;

    private static Vector2 SlotAt(int slot)
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(1280, 720);
        return Middle(InventoryModalLayout.GetSlotRect(in layout, slot));
    }

    // The window draws clear of its slots here, and nothing of it is at the screen's edge.
    private static Vector2 BesideTheWindow => new(8f, 360f);

    private void OpenBagWith(uint item, ushort quantity = 5)
    {
        _session.Items.Returns(new Abstractions.Configuration.Synced.SyncedItemCatalog());
        _fake.Inventory[FirstSlot] = new ItemSlot(item, quantity);
        this.Press(Key.E);
        this.Move(SlotAt(FirstSlot));
    }

    private void Buttons(Vector2 at, bool down, bool wasDown, MouseButton button = MouseButton.Left)
    {
        bool[] current = new bool[8];
        bool[] previous = new bool[8];
        current[(int)button] = down;
        previous[(int)button] = wasDown;
        _mouse = new MouseSnapshot(at, at, Vector2.Zero, current, previous);
        this.Frame();
    }

    private void DragStack(Vector2 from, Vector2 to)
    {
        this.Buttons(from, down: true, wasDown: false);
        this.Buttons(to, down: true, wasDown: true);
        this.Buttons(to, down: false, wasDown: true);
    }

    private void ClickWith(Key held, Vector2 at, MouseButton button = MouseButton.Left)
    {
        this.Move(at);
        bool[] keys = new bool[512];
        keys[(int)held] = true;
        _keyboard = new KeyboardSnapshot(keys, (bool[])keys.Clone());
        this.Buttons(at, down: true, wasDown: false, button);
        this.Buttons(at, down: false, wasDown: true, button);
    }

    private void Type(string text)
    {
        foreach (char ch in text)
        {
            _input.CharacterReceived += Raise.Event<Action<char>>(ch);
        }
    }

    private void Backspace() => _input.EditingKeyTyped += Raise.Event<Action<EditingKeyPress>>(new EditingKeyPress(EditingKey.Backspace));

    private int Carried => _scene.HudRenderer!.InventoryTab.CarriedSlot;

    [Fact]
    public void Bag_DraggedFromASlotToAnother_AsksForOneMove()
    {
        this.OpenBagWith(StarterGameCatalog.IronSword, 1);

        this.DragStack(SlotAt(FirstSlot), SlotAt(SecondSlot));

        _session.Bag.Received(1).TryMoveInventorySlot(FirstSlot, SecondSlot);
        this.Carried.Should().Be(-1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bag_ShiftOrRightClick_QuickMovesTheSlot(bool right)
    {
        this.OpenBagWith(StarterGameCatalog.IronSword, 1);

        if (right)
        {
            this.Click(MouseButton.Right, SlotAt(FirstSlot));
        }
        else
        {
            this.ClickWith(Key.ShiftLeft, SlotAt(FirstSlot));
        }

        _session.Bag.Received(1).TryQuickMoveInventorySlot(FirstSlot);
        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void Bag_ReleasedBesideTheWindow_DropsTheStack()
    {
        this.OpenBagWith(StarterGameCatalog.IronSword, 1);

        this.DragStack(SlotAt(FirstSlot), BesideTheWindow);

        _session.Bag.Received(1).TryDropInventoryItem(FirstSlot, -1);
    }

    [Fact]
    public void Bag_DropKeyOverACarriedStack_DropsOne()
    {
        this.OpenBagWith(ConsumableId(), 5);
        this.Click(MouseButton.Left, SlotAt(FirstSlot));

        this.Press(Key.X);

        _session.Bag.Received(1).TryDropInventoryItem(FirstSlot, 1);
        this.Carried.Should().Be(FirstSlot, "four are left on the pointer");
    }

    [Fact]
    public void Bag_WindowClosedInTheMiddleOfADrag_PutsTheStackBack()
    {
        this.OpenBagWith(StarterGameCatalog.IronSword, 1);
        this.Buttons(SlotAt(FirstSlot), down: true, wasDown: false);
        this.Carried.Should().Be(FirstSlot);

        this.Press(Key.E);
        this.Buttons(SlotAt(SecondSlot), down: false, wasDown: true);
        this.Press(Key.E);
        this.Buttons(SlotAt(SecondSlot), down: false, wasDown: false);

        _session.Bag.DidNotReceiveWithAnyArgs().TryMoveInventorySlot(default, default);
        _session.Bag.DidNotReceiveWithAnyArgs().TryDropInventoryItem(default, default);
        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void Bag_EscapeWithAStackCarried_ClosesTheWindowAndForgetsTheCarry()
    {
        this.OpenBagWith(StarterGameCatalog.IronSword, 1);
        this.Click(MouseButton.Left, SlotAt(FirstSlot));

        this.Press(Key.Escape);
        this.Press(Key.E);
        this.Click(MouseButton.Left, SlotAt(SecondSlot));

        _session.Bag.DidNotReceiveWithAnyArgs().TryMoveInventorySlot(default, default);
        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void Bag_HiddenHud_TakesNoPress()
    {
        this.OpenBagWith(StarterGameCatalog.IronSword, 1);
        this.Hud.IsVisible = false;

        this.DragStack(SlotAt(FirstSlot), SlotAt(SecondSlot));

        _session.Bag.DidNotReceiveWithAnyArgs().TryMoveInventorySlot(default, default);
        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void Bag_DeathScreen_ClosesTheWindowAndForgetsTheCarry()
    {
        this.OpenBagWith(StarterGameCatalog.IronSword, 1);
        this.Click(MouseButton.Left, SlotAt(FirstSlot));

        _session.Death.View.Returns(new DeathView(Contracts.Entities.Death.DeathCause.Monster, 0, "monster.wild_slime.name"));
        this.Frame();
        _session.Death.View.Returns((DeathView?)null);
        this.Frame();

        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeFalse();
        this.Press(Key.E);
        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void Bag_EscapeWithTheSplitQuestionOpen_ClosesTheQuestionFirst()
    {
        this.OpenBagWith(ConsumableId(), 5);
        this.ClickWith(Key.ControlLeft, SlotAt(FirstSlot));
        _scene.HudRenderer!.InventoryTab.Question.IsOpen.Should().BeTrue();

        this.Press(Key.Escape);

        _scene.HudRenderer!.InventoryTab.Question.IsOpen.Should().BeFalse();
        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void Bag_SplitQuestion_TheWheelTurnsItsNumberAndEnterAsks()
    {
        this.OpenBagWith(ConsumableId(), 9);
        this.ClickWith(Key.ControlLeft, SlotAt(FirstSlot));
        int asked = _scene.HudRenderer!.InventoryTab.Question.Quantity;

        this.Scroll(-1f);
        int turned = _scene.HudRenderer!.InventoryTab.Question.Quantity;
        this.Press(Key.Enter);

        turned.Should().NotBe(asked);
        _session.Bag.Received(1).TrySplitInventorySlot(FirstSlot, turned);
        _session.Bag.DidNotReceive().SelectHotbarSlot(Arg.Any<byte>());
    }

    [Fact]
    public void Bag_WindowOpen_TheWheelOverTheBagDoesNotTurnTheHotbar()
    {
        this.OpenBagWith(StarterGameCatalog.IronSword, 1);

        this.Scroll(-1f);

        _session.Bag.DidNotReceive().SelectHotbarSlot(Arg.Any<byte>());
    }

    [Fact]
    public void Bag_NumberKeyOverASlot_BindsItToTheHotbar()
    {
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(1280, 720);
        Vector2 bagSlot = Middle(InventoryModalLayout.GetSlotRect(in layout, PlayerInventoryLayout.BackpackStart));
        _session.Items.Returns(new Abstractions.Configuration.Synced.SyncedItemCatalog());
        _fake.Inventory[PlayerInventoryLayout.BackpackStart] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        this.Press(Key.E);
        this.Move(bagSlot);

        this.Press(Key.Number3);

        _session.Bag.Received(1).TryMoveInventorySlot(PlayerInventoryLayout.BackpackStart, 2);
    }

    [Fact]
    public void Crafting_TypedLettersGoToTheFocusedSearch_AndEscapeLeavesItFirst()
    {
        this.Press(Key.C);
        _scene.HudRenderer!.CraftingTab.Search.IsFocused = true;

        this.Type("ab/");
        this.Backspace();

        _scene.HudRenderer!.CraftingTab.Search.Text.Should().Be("ab");
        this.Hud.Chat.InputLine.IsTyping.Should().BeFalse();

        this.Press(Key.Escape);
        _scene.HudRenderer!.CraftingTab.Search.IsFocused.Should().BeFalse();
        _scene.HudRenderer!.PlayerWindow.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void Slash_WithNoWindow_OpensTheCommandLine_AndWithOne_DoesNot()
    {
        this.Press(Key.E);
        this.Type("/");
        this.Hud.Chat.InputLine.IsTyping.Should().BeFalse();

        this.Press(Key.E);
        this.Type("/");

        this.Hud.Chat.InputLine.IsTyping.Should().BeTrue();
        this.Type("go");
        this.Hud.Chat.Draft.Text.Should().Be("/go");
    }

    private static uint ConsumableId()
    {
        foreach (ItemCatalogEntry entry in new Abstractions.Configuration.Synced.SyncedItemCatalog().Rules.ItemCatalog.All)
        {
            if (entry.Rarity == ItemRarity.Common && entry.MaxStack > 9)
            {
                return entry.Id;
            }
        }

        throw new InvalidOperationException("The catalog has no common stack.");
    }
}
