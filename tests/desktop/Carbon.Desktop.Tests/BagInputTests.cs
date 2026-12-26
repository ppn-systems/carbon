// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Behaviour of the bag page's mouse and keyboard handling (ADR-020): which session commands a gesture sends, and which
/// gestures send nothing. Driven frame by frame through a recording session and the player window of a HUD that draws
/// nothing.
/// </summary>
public sealed class BagInputTests : IAsyncDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const int BackpackSlot = PlayerInventoryLayout.BackpackStart + 3;
    private const int OtherBackpackSlot = PlayerInventoryLayout.BackpackStart + 7;

    private static readonly Vector2 s_outside = new(8f, 360f);

    private readonly RecordingWorldSession _session = new();
    private readonly HudUiState _state = new();
    private readonly UiScaleState _ui = new(() => null);
    private readonly HudOverlayRenderer _hud;
    private readonly uint _commonStackable;
    private readonly uint _rareStackable;

    public BagInputTests()
    {
        _hud = new HudOverlayRenderer(Substitute.For<IGraphicsDevice>(), string.Empty,
            Substitute.For<IVectorArtLibrary>(), _state, _ui, PlayerFiles.InMemory());
        _ = _hud.PlayerWindow.OpenOrToggle(_session, PlayerModalTab.Inventory);
        ItemCatalogEntry[] all = _session.Items.Rules.ItemCatalog.All.ToArray();
        _commonStackable = all.First(static i => i.Rarity == ItemRarity.Common && i.MaxStack > 1).Id;
        _rareStackable = all.First(static i => i.Rarity >= ItemRarity.Rare && i.MaxStack > 1).Id;
    }

    private ToastFeedWidget Feed =>
        ((ToastsElement)typeof(HudOverlayRenderer).GetField("_toasts", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_hud)!).Feed;

    private InventoryDialogState Question => _hud.InventoryTab.Question;

    private int Carried => _hud.InventoryTab.CarriedSlot;

    private static PlayerModalLayout Layout => InventoryModalLayout.Compute(Width, Height, showCreativeCatalog: false);

    private static Vector2 SlotAt(int slot)
    {
        PlayerModalLayout layout = Layout;
        return Centre(InventoryModalLayout.GetSlotRect(in layout, slot));
    }

    private static Vector2 EmptyModalArea => new(Layout.Ox + 5f, Layout.Oy + 5f);

    private Vector2 DialogButtonAt(InventoryDialogButton button) =>
        Centre(_hud.InventoryTab.Widget.Question.ButtonRect(button, Width, Height));

    private static Vector2 Centre(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));

    public async ValueTask DisposeAsync()
    {
        _hud.Dispose();
        _ui.Dispose();
        await _session.DisposeAsync().ConfigureAwait(false);
    }

    // ---- drag and drop between slots ----

    [Fact]
    public void Frame_HoldDragReleasedOnAnotherSlot_SendsExactlyOneMove()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);

        this.Press(SlotAt(BackpackSlot));
        this.Carried.Should().Be(BackpackSlot, "pressing on a filled slot picks it up");
        this.Hold(SlotAt(OtherBackpackSlot));
        this.Release(SlotAt(OtherBackpackSlot));
        this.Idle(SlotAt(OtherBackpackSlot));

        _session.Commands.Should().Equal($"Move({BackpackSlot},{OtherBackpackSlot})");
        this.Carried.Should().Be(-1);
    }

    [Theory]
    [InlineData(PlayerModalTab.Inventory)]
    [InlineData(PlayerModalTab.Crafting)]
    public void OpenOrToggle_ClosingOrLeavingTheBagWithAStackCarried_PutsItDown(PlayerModalTab tab)
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);
        this.Press(SlotAt(BackpackSlot));

        _ = _hud.PlayerWindow.OpenOrToggle(_session, tab);

        this.Carried.Should().Be(-1);
        _session.Commands.Should().BeEmpty();
    }

    [Fact]
    public void Frame_ClickPickUpThenClickTarget_MovesOnSecondClick()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);

        this.Press(SlotAt(BackpackSlot));
        this.Release(SlotAt(BackpackSlot));
        _session.Commands.Should().BeEmpty("releasing on the source slot switches to click-carry instead of moving");
        this.Carried.Should().Be(BackpackSlot);

        this.Press(SlotAt(OtherBackpackSlot));

        _session.Commands.Should().Equal($"Move({BackpackSlot},{OtherBackpackSlot})");
        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void Frame_CarriedItemClickedBackOntoItsOwnSlot_PutsItDownWithoutCommand()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);
        this.Press(SlotAt(BackpackSlot));
        this.Release(SlotAt(BackpackSlot));

        this.Press(SlotAt(BackpackSlot));

        _session.Commands.Should().BeEmpty();
        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void Frame_CarriedItemClickedOnEmptyModalArea_CancelsWithoutCommand()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);
        this.Press(SlotAt(BackpackSlot));
        this.Release(SlotAt(BackpackSlot));

        this.Press(EmptyModalArea);

        _session.Commands.Should().BeEmpty("clicking inside the window but off any slot cancels the carry");
        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void Frame_HoldDragReleasedOffSlotBeyondDeadZone_CancelsWithoutCommand()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);

        this.Press(SlotAt(BackpackSlot));
        this.Release(EmptyModalArea);

        _session.Commands.Should().BeEmpty();
        this.Carried.Should().Be(-1, "a real drag that ends off every slot is a cancel, not a click-carry");
    }

    [Fact]
    public void Frame_PressOnEmptySlot_PicksNothingUp()
    {
        this.Press(SlotAt(BackpackSlot));
        this.Release(SlotAt(BackpackSlot));
        this.Press(SlotAt(OtherBackpackSlot));

        _session.Commands.Should().BeEmpty("an empty slot cannot be carried, so the second click has nothing to place");
        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void Frame_MoveRejectedBySession_StillClearsCarry()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);
        _session.CommandResult = false;
        this.Press(SlotAt(BackpackSlot));
        this.Release(SlotAt(BackpackSlot));

        this.Press(SlotAt(OtherBackpackSlot));

        _session.Commands.Should().Equal($"Move({BackpackSlot},{OtherBackpackSlot})");
        this.Carried.Should().Be(-1, "a rejected move must not leave the cursor stuck holding the item");
    }

    // ---- quick move ----

    [Fact]
    public void Frame_ShiftClickOnSlot_QuickMovesWithoutPickingUp()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);

        this.Press(SlotAt(BackpackSlot), shift: true);

        _session.Commands.Should().Equal($"QuickMove({BackpackSlot})");
        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void Frame_RightClickOnSlot_QuickMoves()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);

        this.Frame(SlotAt(BackpackSlot), rightPressed: true);

        _session.Commands.Should().Equal($"QuickMove({BackpackSlot})");
    }

    // ---- closing ----

    [Fact]
    public void Frame_ClickOutsideModalWithNothingCarried_ClosesWindowWithoutCommand()
    {
        this.Press(s_outside);

        _hud.PlayerWindow.IsOpen.Should().BeFalse();
        _session.Commands.Should().BeEmpty();
    }

    // ---- drop (outside the window) ----

    [Fact]
    public void Frame_CommonStackDraggedOutsideModal_DropsWholeStackImmediately()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);

        this.Press(SlotAt(BackpackSlot));
        this.Release(s_outside);

        _session.Commands.Should().ContainSingle().Which.Should().Be($"Drop({BackpackSlot},-1)", "-1 means the whole stack");
        this.Question.IsOpen.Should().BeFalse();
        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void Frame_RareItemDraggedOutsideModal_AsksBeforeDropping()
    {
        _session[BackpackSlot] = new ItemSlot(_rareStackable, 3);

        this.Press(SlotAt(BackpackSlot));
        this.Release(s_outside);

        _session.Commands.Should().BeEmpty("rare items need a confirmation before they hit the ground");
        this.Question.Kind.Should().Be(InventoryDialogKind.ConfirmDrop);
        this.Question.SlotIndex.Should().Be(BackpackSlot);

        this.Press(this.DialogButtonAt(InventoryDialogButton.Confirm));

        _session.Commands.Should().Equal($"Drop({BackpackSlot},-1)");
        this.Question.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Frame_EnterOnADropConfirmation_DropsNothing()
    {
        _session[BackpackSlot] = new ItemSlot(_rareStackable, 3);
        this.Press(SlotAt(BackpackSlot));
        this.Release(s_outside);

        this.Frame(EmptyModalArea, confirm: true);

        _session.Commands.Should().BeEmpty("Enter never confirms what destroys without focus on the button");
        this.Question.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void Frame_RareDropConfirmationCancelled_DropsNothing()
    {
        _session[BackpackSlot] = new ItemSlot(_rareStackable, 3);
        this.Press(SlotAt(BackpackSlot));
        this.Release(s_outside);

        this.Press(this.DialogButtonAt(InventoryDialogButton.Cancel));

        _session.Commands.Should().BeEmpty();
        this.Question.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Frame_RightClickOutsideWhileCarryingStack_DropsOneAndKeepsCarrying()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);
        this.Press(SlotAt(BackpackSlot));
        this.Release(SlotAt(BackpackSlot));

        this.Frame(s_outside, rightPressed: true);

        _session.Commands.Should().Equal($"Drop({BackpackSlot},1)");
        this.Carried.Should().Be(BackpackSlot, "the rest of the stack stays on the cursor");
    }

    [Fact]
    public void Frame_RightClickOutsideWhileCarryingLastItem_DropsItAndClearsCarry()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 1);
        this.Press(SlotAt(BackpackSlot));
        this.Release(SlotAt(BackpackSlot));

        this.Frame(s_outside, rightPressed: true);

        _session.Commands.Should().Equal($"Drop({BackpackSlot},1)");
        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void Frame_RightClickOutsideWhileCarryingRareItem_AsksToDropOne()
    {
        _session[BackpackSlot] = new ItemSlot(_rareStackable, 3);
        this.Press(SlotAt(BackpackSlot));
        this.Release(SlotAt(BackpackSlot));

        this.Frame(s_outside, rightPressed: true);

        _session.Commands.Should().BeEmpty();
        this.Question.Kind.Should().Be(InventoryDialogKind.ConfirmDrop);
        this.Question.Quantity.Should().Be(1);
        this.Carried.Should().Be(-1, "the cursor lets go while the dialog asks");
    }

    [Fact]
    public void RequestDrop_EquippedSlot_AlwaysAsksFirst()
    {
        _session[PlayerInventoryLayout.HeadSlot] = new ItemSlot(_commonStackable, 1);

        bool asked = this.RequestDrop(PlayerInventoryLayout.HeadSlot, -1);

        asked.Should().BeTrue();
        _session.Commands.Should().BeEmpty();
        this.Question.Kind.Should().Be(InventoryDialogKind.ConfirmDrop);
    }

    [Fact]
    public void RequestDrop_EnhancedCommonItem_AsksFirst()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 1, InstanceId: 77, UpgradeLevel: 2);

        this.RequestDrop(BackpackSlot, -1).Should().BeTrue();
        _session.Commands.Should().BeEmpty();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(PlayerInventoryLayout.TotalCapacity)]
    public void RequestDrop_SlotOutOfRange_SendsNothing(int slot)
    {
        this.RequestDrop(slot, 1).Should().BeFalse();

        _session.Commands.Should().BeEmpty();
        this.Question.IsOpen.Should().BeFalse();
    }

    // ---- split ----

    [Fact]
    public void Frame_CtrlClickStackThenAdjustAndConfirm_SplitsChosenQuantity()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 20);

        this.Press(SlotAt(BackpackSlot), ctrl: true);
        this.Question.Kind.Should().Be(InventoryDialogKind.Split);
        this.Question.Quantity.Should().Be(10, "the split dialog starts at half the stack");
        this.Carried.Should().Be(-1, "ctrl-click opens the dialog instead of picking up");

        this.Press(this.DialogButtonAt(InventoryDialogButton.Plus));
        this.Press(this.DialogButtonAt(InventoryDialogButton.Minus), shift: true);
        this.Press(this.DialogButtonAt(InventoryDialogButton.Confirm));

        _session.Commands.Should().ContainSingle().Which.Should().Be($"Split({BackpackSlot},1)", "10 + 1 - 10 = 1");
        this.Question.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void Frame_PlusOfTheSplitQuestionHeldPastTheDelay_RunsTheNumberUp()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 40);
        this.Press(SlotAt(BackpackSlot), ctrl: true);
        Vector2 plus = this.DialogButtonAt(InventoryDialogButton.Plus);
        this.Press(plus);
        this.Question.Quantity.Should().Be(21, "the press itself steps once");

        this.Frame(plus, leftDown: true, dt: 0.3f);
        this.Question.Quantity.Should().Be(21, "a short hold does not repeat");
        for (int i = 0; i < 5; i++)
        {
            this.Frame(plus, leftDown: true, dt: 0.1f);
        }

        this.Question.Quantity.Should().Be(26);
    }

    [Fact]
    public void Frame_SplitConfirmedWithEnterKey_SplitsWithoutClicking()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 8);
        this.Press(SlotAt(BackpackSlot), ctrl: true);

        this.Frame(EmptyModalArea, confirm: true);

        _session.Commands.Should().Equal($"Split({BackpackSlot},4)");
    }

    [Fact]
    public void Frame_CtrlClickSingleItem_ExplainsInsteadOfOpeningSplit()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 1);

        this.Press(SlotAt(BackpackSlot), ctrl: true);

        this.Question.IsOpen.Should().BeFalse();
        this.Feed.DisplayText(0).Should().Be(GameText.Get("inventory.split.needs_stack"));
        _session.Commands.Should().BeEmpty();
    }

    [Fact]
    public void Frame_ClickOutsideOpenDialog_ClosesItWithoutCommand()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 8);
        this.Press(SlotAt(BackpackSlot), ctrl: true);

        this.Press(EmptyModalArea);

        this.Question.IsOpen.Should().BeFalse();
        _session.Commands.Should().BeEmpty();
    }

    [Fact]
    public void Frame_DialogOpen_SwallowsSlotClicksAndShortcuts()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 8);
        _session[OtherBackpackSlot] = new ItemSlot(_commonStackable, 3);
        this.Press(SlotAt(BackpackSlot), ctrl: true);

        // A frame with no left click: the split dialog owns it, so right-press and shift on another slot do nothing.
        this.Frame(SlotAt(OtherBackpackSlot), rightPressed: true);
        this.Frame(SlotAt(OtherBackpackSlot), shift: true);

        _session.Commands.Should().BeEmpty();
        this.Question.Kind.Should().Be(InventoryDialogKind.Split);
        this.Question.SlotIndex.Should().Be(BackpackSlot);
        this.BindToHotbar(0, SlotAt(OtherBackpackSlot)).Should().BeFalse();
        _session.Commands.Should().BeEmpty("hotbar binding is disabled while a dialog is open");
    }

    [Fact]
    public void Frame_ItemChangedUnderOpenDialog_ClosesDialogAndSendsNothing()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 8);
        this.Press(SlotAt(BackpackSlot), ctrl: true);

        _session[BackpackSlot] = new ItemSlot(_rareStackable, 8); // a server update replaced the stack
        this.Frame(EmptyModalArea, confirm: true);

        _session.Commands.Should().BeEmpty("confirming a stale dialog would split an item the player never chose");
        this.Question.IsOpen.Should().BeFalse();
    }

    // ---- hotbar binding ----

    [Fact]
    public void TryBindHoveredSlotToHotbar_HoveringFilledBackpackSlot_MovesItToThatHotbarKey()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);

        bool consumed = this.BindToHotbar(2, SlotAt(BackpackSlot));

        consumed.Should().BeTrue();
        _session.Commands.Should().Equal($"Move({BackpackSlot},2)");
    }

    [Fact]
    public void TryBindHoveredSlotToHotbar_WhileCarrying_ClearsCarry()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);
        this.Press(SlotAt(BackpackSlot));
        this.Release(SlotAt(BackpackSlot));

        this.BindToHotbar(0, SlotAt(BackpackSlot)).Should().BeTrue();

        this.Carried.Should().Be(-1);
    }

    [Fact]
    public void TryBindHoveredSlotToHotbar_HoveringTheSameHotbarSlot_ConsumesKeyWithoutMove()
    {
        _session[2] = new ItemSlot(_commonStackable, 5);

        bool consumed = this.BindToHotbar(2, SlotAt(2));

        consumed.Should().BeTrue("the key must not fall through to hotbar selection while hovering a filled slot");
        _session.Commands.Should().BeEmpty();
    }

    [Fact]
    public void TryBindHoveredSlotToHotbar_HoveringEmptySlot_LetsKeyFallThrough()
    {
        this.BindToHotbar(2, SlotAt(BackpackSlot)).Should().BeFalse();

        _session.Commands.Should().BeEmpty();
    }

    [Fact]
    public void TryBindHoveredSlotToHotbar_NotHoveringAnySlot_LetsKeyFallThrough()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);

        this.BindToHotbar(2, EmptyModalArea).Should().BeFalse();

        _session.Commands.Should().BeEmpty();
    }

    [Fact]
    public void TryBindHoveredSlotToHotbar_HotbarIndexOutOfRange_SendsNothing()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);

        _ = this.BindToHotbar(PlayerInventoryLayout.HotbarCount, SlotAt(BackpackSlot));

        _session.Commands.Should().BeEmpty();
    }

    // ---- favourites ----

    [Fact]
    public void Frame_AltClick_TogglesTheFavouriteByItemIdAndPicksNothingUp()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);

        this.Frame(SlotAt(BackpackSlot), leftPressed: true, leftDown: true, alt: true);

        _hud.State.Marks.IsFavorite(_commonStackable).Should().BeTrue();
        this.Carried.Should().Be(-1);
        _session.Commands.Should().BeEmpty();

        this.Frame(SlotAt(BackpackSlot), leftPressed: true, leftDown: true, alt: true);

        _hud.State.Marks.IsFavorite(_commonStackable).Should().BeFalse();
    }

    [Fact]
    public void RequestDrop_Favourite_AsksOnceThenDrops()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);
        _ = _hud.State.Marks.ToggleFavorite(_commonStackable);

        this.RequestDrop(BackpackSlot, -1).Should().BeTrue();
        _session.Commands.Should().BeEmpty();
        this.Frame(this.DialogButtonAt(InventoryDialogButton.Confirm), leftPressed: true);

        _session.Commands.Should().Equal($"Drop({BackpackSlot},-1)");
        this.Question.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void RequestDestroy_Favourite_AsksFirstAndAnythingElseDoesNot()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);
        _session[OtherBackpackSlot] = new ItemSlot(_rareStackable, 1);
        _ = _hud.State.Marks.ToggleFavorite(_commonStackable);

        this.Requests.Destroy(_session, BackpackSlot);

        this.Question.Kind.Should().Be(InventoryDialogKind.ConfirmDestroy);
        _session.Commands.Should().BeEmpty();
        this.Frame(this.DialogButtonAt(InventoryDialogButton.Confirm), leftPressed: true);
        this.Requests.Destroy(_session, OtherBackpackSlot);

        _session.Commands.Should().Equal($"Destroy({BackpackSlot},0)", $"Destroy({OtherBackpackSlot},0)");
        this.Question.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void RequestClearBag_FavouriteInTheBag_AsksFirst()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);
        _ = _hud.State.Marks.ToggleFavorite(_commonStackable);

        this.Requests.Clear(_session);

        this.Question.Kind.Should().Be(InventoryDialogKind.ConfirmClearBag);
        _session.Commands.Should().BeEmpty();
        this.Frame(this.DialogButtonAt(InventoryDialogButton.Confirm), leftPressed: true);

        _session.Commands.Should().Equal("Creative(ClearBackpack)");
        this.Question.IsOpen.Should().BeFalse();
    }

    [Fact]
    public void RequestClearBag_NoFavourite_ClearsAtOnce()
    {
        _session[BackpackSlot] = new ItemSlot(_commonStackable, 5);

        this.Requests.Clear(_session);

        _session.Commands.Should().Equal("Creative(ClearBackpack)");
        this.Question.IsOpen.Should().BeFalse();
    }

    // ---- frame helpers ----

    private void Press(Vector2 mouse, bool shift = false, bool ctrl = false) =>
        this.Frame(mouse, leftPressed: true, leftDown: true, shift: shift, ctrl: ctrl);

    private void Hold(Vector2 mouse) => this.Frame(mouse, leftDown: true);

    private void Release(Vector2 mouse) => this.Frame(mouse);

    private void Idle(Vector2 mouse) => this.Frame(mouse);

    private void Frame(
        Vector2 mouse,
        bool leftPressed = false,
        bool leftDown = false,
        bool rightPressed = false,
        bool shift = false,
        bool ctrl = false,
        bool confirm = false,
        bool alt = false,
        float dt = 0f)
    {
        HudWindowInput frame = new(mouse, Width, Height, leftPressed, leftDown, rightPressed, shift, Confirm: confirm, Ctrl: ctrl, Alt: alt, Dt: dt);
        _hud.Input.DeliverInput(_session, in frame);
    }

    private bool BindToHotbar(byte index, Vector2 mouse) =>
        _hud.InventoryTab.TryTakeNumberKey(_session, index, shift: false, mouse, Width, Height);

    private BagRequests Requests => new(this.Question, _hud.State.Marks, this.Feed);

    private bool RequestDrop(int slot, int quantity) => this.Requests.Drop(_session, slot, quantity);
}
