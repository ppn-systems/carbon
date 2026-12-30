// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Contracts.Social.Parties;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Input;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Keyboard and mouse to <see cref="DesktopInputFrame"/> mapping. Every gameplay and inventory action reads this
/// frame, so the important property is edge-triggering: a held key fires its action once, not every frame.
/// </summary>
public sealed class DesktopInputControllerTests
{
    [Fact]
    public void Poll_OpposingMovementKeys_CancelOut()
    {
        DesktopInputFrame frame = DesktopInputController.Poll(Input.Held(Key.W, Key.S, Key.D));

        frame.MoveDirection.Should().Be(new Vector2(1f, 0f), "up and down cancel, right remains");
    }

    [Fact]
    public void Poll_ArrowKeysAndWasd_MoveTheSameWay()
    {
        DesktopInputController.Poll(Input.Held(Key.Up, Key.Left)).MoveDirection
            .Should().Be(DesktopInputController.Poll(Input.Held(Key.W, Key.A)).MoveDirection);
    }

    [Theory]
    [InlineData(Key.Enter)]
    [InlineData(Key.KeypadEnter)]
    public void Poll_EitherEnterKey_Confirms(Key key)
    {
        DesktopInputController.Poll(Input.Pressed(key)).ConfirmPressed.Should().BeTrue();
        DesktopInputController.Poll(Input.Held(key)).ConfirmPressed.Should().BeFalse("a held Enter confirms one dialog, not the next one too");
    }

    [Theory]
    [InlineData(Key.Number1, 0)]
    [InlineData(Key.Number5, 4)]
    [InlineData(Key.Number9, 8)]
    [InlineData(Key.Keypad1, 0)]
    [InlineData(Key.Keypad9, 8)]
    public void Poll_NumberKey_SelectsZeroBasedHotbarSlot(Key key, int slot)
    {
        DesktopInputController.Poll(Input.Pressed(key)).NumberSlotPressed.Should().Be((byte)slot);
        DesktopInputController.Poll(Input.Held(key)).NumberSlotPressed.Should().BeNull("a held number key binds or selects once");
    }

    [Fact]
    public void Poll_NoNumberKey_SelectsNoSlot() =>
        DesktopInputController.Poll(Input.Pressed(Key.Number0)).NumberSlotPressed.Should().BeNull("0 is not a hotbar key");

    [Theory]
    [InlineData(Key.ShiftLeft)]
    [InlineData(Key.ShiftRight)]
    public void Poll_EitherShift_HoldsShiftAndSprints(Key key)
    {
        DesktopInputFrame frame = DesktopInputController.Poll(Input.Held(key));

        frame.ShiftHeld.Should().BeTrue();
        frame.Sprint.Should().BeTrue();
    }

    [Theory]
    [InlineData(Key.ControlLeft)]
    [InlineData(Key.ControlRight)]
    public void Poll_EitherControl_HoldsCtrl(Key key) =>
        DesktopInputController.Poll(Input.Held(key)).CtrlHeld.Should().BeTrue("ctrl-click opens the split dialog");

    [Theory]
    [InlineData(Key.AltLeft)]
    [InlineData(Key.AltRight)]
    public void Poll_EitherAlt_HoldsAlt(Key key) =>
        DesktopInputController.Poll(Input.Held(key)).AltHeld.Should().BeTrue("alt-click marks a favourite");

    [Theory]
    [InlineData(Key.AltLeft, null, PartyPingKind.Go)]
    [InlineData(Key.AltRight, Key.ShiftLeft, PartyPingKind.Danger)]
    [InlineData(Key.AltLeft, Key.ControlRight, PartyPingKind.Loot)]
    public void Poll_ThePingKeyHeld_AsksForAPingOfTheModifiersKind(Key ping, Key? modifier, PartyPingKind kind)
    {
        DesktopInputFrame frame = DesktopInputController.Poll(modifier is { } held ? Input.Held(ping, held) : Input.Held(ping));

        frame.PingHeld.Should().BeTrue();
        frame.PingPressed.Should().BeFalse();
        frame.PingKind.Should().Be(kind);
    }

    [Fact]
    public void Poll_APingReboundToAMouseButton_PressesAndLeavesAlt()
    {
        KeyBindings keys = new();
        _ = keys.Assign(GameAction.Ping, InputBinding.Of(InputButton.Middle));

        IInputState input = Input.Clicked(MouseButton.Middle, held: false);
        DesktopInputFrame frame = DesktopInputController.Poll(input, keys, new PressOwners().Decide(input.Mouse, keys, PointerPlace.Open));

        frame.PingPressed.Should().BeTrue();
        frame.MiddleClickPressed.Should().BeFalse("the button is the ping's now");
        DesktopInputController.Poll(Input.Held(Key.AltLeft), keys).PingHeld.Should().BeFalse();
    }

    [Fact]
    public void Poll_APingReboundToControl_IsNotAlwaysALootPing()
    {
        KeyBindings keys = new();
        _ = keys.Assign(GameAction.Ping, InputBinding.Of(InputKey.ControlLeft));

        DesktopInputController.Poll(Input.Held(Key.ControlLeft), keys).PingKind.Should().Be(PartyPingKind.Go);
    }

    [Theory]
    [InlineData(1f, -1)]
    [InlineData(-1f, 1)]
    [InlineData(0.005f, 0)]
    public void Poll_ScrollWheel_StepsHotbarSelection(float scrollY, int expectedDelta) =>
        DesktopInputController.Poll(Input.Scrolled(scrollY)).ScrollSlotDelta.Should().Be(expectedDelta);

    [Fact]
    public void Poll_LeftButtonHeld_IsDownButNotPressedAgain()
    {
        DesktopInputFrame first = DesktopInputController.Poll(Input.Clicked(MouseButton.Left, held: false));
        DesktopInputFrame second = DesktopInputController.Poll(Input.Clicked(MouseButton.Left, held: true));

        first.LeftClickPressed.Should().BeTrue();
        first.LeftMouseDown.Should().BeTrue();
        second.LeftClickPressed.Should().BeFalse("a drag must not pick the item up again every frame");
        second.LeftMouseDown.Should().BeTrue("the inventory drag reads the held state");
    }

    [Fact]
    public void Poll_NothingPressed_ProducesAnIdleFrame()
    {
        DesktopInputFrame frame = DesktopInputController.Poll(Input.Held());

        frame.MoveDirection.Should().Be(Vector2.Zero);
        frame.NumberSlotPressed.Should().BeNull();
        frame.SkillSlotPressed.Should().BeNull();
        frame.ZoomMultiplier.Should().BeNull();
        frame.LeftClickPressed.Should().BeFalse();
    }

    [Fact]
    public void Poll_EveryDefaultKey_TriggersItsAction()
    {
        (GameAction Action, Func<DesktopInputFrame, bool> Fired)[] rows =
        [
            (GameAction.Jump, f => f.JumpPressed),
            (GameAction.LockTarget, f => f.CycleTargetPressed),
            (GameAction.Interact, f => f.InteractOrPickupPressed),
            (GameAction.Harvest, f => f.HarvestPressed),
            (GameAction.Door, f => f.ToggleDoorPressed),
            (GameAction.Drop, f => f.DropItemPressed),
            (GameAction.Rest, f => f.ToggleRestPressed),
            (GameAction.Chat, f => f.ChatPressed),
            (GameAction.Inventory, f => f.ToggleInventoryPressed),
            (GameAction.Craft, f => f.ToggleCraftPressed),
            (GameAction.Forge, f => f.ToggleForgePressed),
            (GameAction.Repair, f => f.ToggleRepairPressed),
            (GameAction.Build, f => f.ToggleBuildPalettePressed),
            (GameAction.Rotate, f => f.RotateBlueprintPressed),
            (GameAction.Demolish, f => f.DemolishStructurePressed),
            (GameAction.Social, f => f.ToggleSocialPressed),
            (GameAction.Map, f => f.ToggleMinimapPressed),
            (GameAction.Codex, f => f.ToggleCodexPressed),
            (GameAction.Quests, f => f.ToggleQuestsPressed),
            (GameAction.Pets, f => f.TogglePetsPressed),
            (GameAction.HideHud, f => f.ToggleHudPressed),
            (GameAction.Screenshot, f => f.ScreenshotPressed),
        ];

        foreach ((GameAction action, Func<DesktopInputFrame, bool> fired) in rows)
        {
            fired(DesktopInputController.Poll(Input.Pressed((Key)KeyBindings.Default(action).Key))).Should().BeTrue($"the default key of {action}");
        }
    }

    [Fact]
    public void Poll_ReboundAction_FiresOnTheNewKeyOnly()
    {
        KeyBindings keys = new();
        _ = keys.Assign(GameAction.Inventory, InputBinding.Of(InputKey.I));

        DesktopInputController.Poll(Input.Pressed(Key.I), keys).ToggleInventoryPressed.Should().BeTrue();
        DesktopInputController.Poll(Input.Pressed(Key.E), keys).ToggleInventoryPressed.Should().BeFalse();
    }

    [Fact]
    public void Poll_ReboundMovement_KeepsTheArrowKeys()
    {
        KeyBindings keys = new();
        _ = keys.Assign(GameAction.MoveUp, InputBinding.Of(InputKey.I));

        DesktopInputController.Poll(Input.Held(Key.I), keys).MoveDirection.Should().Be(new Vector2(0f, -1f));
        DesktopInputController.Poll(Input.Held(Key.W), keys).MoveDirection.Should().Be(Vector2.Zero);
        DesktopInputController.Poll(Input.Held(Key.Up), keys).MoveDirection.Should().Be(new Vector2(0f, -1f));
    }

    [Theory]
    [InlineData(Key.ControlLeft)]
    [InlineData(Key.ControlRight)]
    public void Poll_CtrlNumber_CastsTheSkillAndLeavesTheHotbar(Key ctrl)
    {
        DesktopInputFrame frame = DesktopInputController.Poll(Input.Pressed(ctrl, Key.Number3));

        frame.SkillSlotPressed.Should().Be(2);
        frame.NumberSlotPressed.Should().BeNull("Ctrl+3 is the third skill, not the third slot");
    }

    [Fact]
    public void Poll_NumberAlone_SelectsTheSlotAndCastsNothing()
    {
        DesktopInputFrame frame = DesktopInputController.Poll(Input.Pressed(Key.Number3));

        frame.NumberSlotPressed.Should().Be(2);
        frame.SkillSlotPressed.Should().BeNull();
    }

    [Fact]
    public void Poll_SprintingWithAMovementKeyAndANumber_SelectsTheSlot()
    {
        DesktopInputFrame frame = DesktopInputController.Poll(Input.Pressed(Key.ShiftLeft, Key.W, Key.Number3));

        frame.Sprint.Should().BeTrue();
        frame.MoveDirection.Should().Be(new Vector2(0f, -1f));
        frame.NumberSlotPressed.Should().Be(2);
        frame.SkillSlotPressed.Should().BeNull();
    }

    [Fact]
    public void Poll_SkillOnCtrlWithAMovementKey_CastsWithoutStoppingTheWalk()
    {
        KeyBindings keys = new();
        _ = keys.Assign(GameAction.Skill1, InputBinding.Of(InputKey.W, ctrl: true));

        DesktopInputFrame frame = DesktopInputController.Poll(Input.Pressed(Key.ControlLeft, Key.W), keys);

        frame.SkillSlotPressed.Should().Be(0);
        frame.MoveDirection.Should().Be(new Vector2(0f, -1f));
    }

    [Fact]
    public void Poll_CtrlWithAKeyNoCtrlBindingUses_StillFiresIt()
    {
        DesktopInputFrame frame = DesktopInputController.Poll(Input.Pressed(Key.ControlLeft, Key.Space));

        frame.JumpPressed.Should().BeTrue();
    }

    [Fact]
    public void Poll_ReboundSprint_ShiftNoLongerSprints()
    {
        KeyBindings keys = new();
        _ = keys.Assign(GameAction.Sprint, InputBinding.Of(InputKey.H));

        DesktopInputController.Poll(Input.Held(Key.H), keys).Sprint.Should().BeTrue();
        DesktopInputFrame shift = DesktopInputController.Poll(Input.Held(Key.ShiftLeft), keys);
        shift.Sprint.Should().BeFalse();
        shift.ShiftHeld.Should().BeTrue("shift-click keeps its meaning in windows");
    }

    [Fact]
    public void Poll_ActionOnAMouseButton_FiresAndTakesTheButtonsOwnJob()
    {
        KeyBindings keys = new();
        _ = keys.Assign(GameAction.Jump, InputBinding.Of(InputButton.Middle));
        _ = keys.Assign(GameAction.Harvest, InputBinding.Of(InputButton.Right));

        IInputState middleClick = Input.Clicked(MouseButton.Middle, held: false);
        DesktopInputFrame middle = DesktopInputController.Poll(middleClick, keys, new PressOwners().Decide(middleClick.Mouse, keys, PointerPlace.Open));
        middle.JumpPressed.Should().BeTrue();
        middle.MiddleClickPressed.Should().BeFalse("the button no longer picks a creative block");
        IInputState rightClick = Input.Clicked(MouseButton.Right, held: false);
        DesktopInputFrame right = DesktopInputController.Poll(rightClick, keys, new PressOwners().Decide(rightClick.Mouse, keys, PointerPlace.Open));
        right.HarvestPressed.Should().BeTrue();
        right.RightClickPressed.Should().BeFalse("the button no longer demolishes");
    }

    [Fact]
    public void Poll_Attack_FollowsItsBinding()
    {
        DesktopInputController.Poll(Input.Clicked(MouseButton.Left, held: false)).AttackPressed.Should().BeTrue();

        KeyBindings keys = new();
        _ = keys.Assign(GameAction.Attack, InputBinding.Of(InputKey.H));

        DesktopInputController.Poll(Input.Clicked(MouseButton.Left, held: false), keys).AttackPressed.Should().BeFalse();
        DesktopInputController.Poll(Input.Pressed(Key.H), keys).AttackPressed.Should().BeTrue();
        DesktopInputController.Poll(Input.Held(Key.H), keys).AttackDown.Should().BeTrue();
    }

    [Fact]
    public void Poll_AllBindings_AllocatesNothing()
    {
        KeyBindings keys = new();
        Input input = Input.Pressed(Key.ControlLeft, Key.Number1, Key.W);

        AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 100, call => _ = DesktopInputController.Poll(input, keys));

        window.Bytes.Should().Be(0L, window.ToString());
    }

    [Fact]
    public void ControlsPage_EveryRow_IsInsideTheCardAndOverlapsNoOther()
    {
        (float ox, float oy, float width, float height) = SettingsModalLayout.Frame(SettingsPage.Controls, 1280, 720);
        RectangleF done = SettingsModalLayout.GetDoneButtonRect(ox, oy, width, SettingsPage.Controls);
        RectangleF reset = SettingsModalLayout.GetControlsResetRect(ox, oy);
        float cardBottom = oy + 52f + SettingsModalLayout.ControlsCardHeight;
        RectangleF[] rows = [.. Enum.GetValues<GameAction>().Select(a => SettingsModalLayout.GetControlRowRect(ox, oy, a))];

        width.Should().BeLessThanOrEqualTo(1280f);
        height.Should().BeLessThanOrEqualTo(720f);
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i].X.Should().BeGreaterThanOrEqualTo(ox);
            rows[i].Right.Should().BeLessThanOrEqualTo(ox + width);
            rows[i].Bottom.Should().BeLessThanOrEqualTo(cardBottom - 24f, "the status line stays under every row");
            for (int j = i + 1; j < rows.Length; j++)
            {
                bool apart = rows[i].Right <= rows[j].X || rows[j].Right <= rows[i].X || rows[i].Bottom <= rows[j].Y || rows[j].Bottom <= rows[i].Y;
                apart.Should().BeTrue($"rows {i} and {j} take separate clicks");
            }
        }

        (reset.Right <= done.X).Should().BeTrue("Reset and Done take separate clicks");
    }

    private sealed class Input(KeyboardSnapshot keyboard, MouseSnapshot mouse) : IInputState
    {
        private const int KeySlots = 512;
        private const int ButtonSlots = 16;

        public event Action<char>? CharacterReceived
        {
            add { }
            remove { }
        }

        public event Action<EditingKeyPress>? EditingKeyTyped
        {
            add { }
            remove { }
        }

        public KeyboardSnapshot Keyboard { get; } = keyboard;

        public MouseSnapshot Mouse { get; } = mouse;

        /// <summary>Keys down this frame and the previous one (held).</summary>
        public static Input Held(params Key[] keys) => new(new KeyboardSnapshot(Keys(keys), Keys(keys)), IdleMouse());

        /// <summary>Keys down this frame only (just pressed).</summary>
        public static Input Pressed(params Key[] keys) => new(new KeyboardSnapshot(Keys(keys), Keys()), IdleMouse());

        public static Input Scrolled(float scrollY) =>
            new(new KeyboardSnapshot(Keys(), Keys()), new MouseSnapshot(Vector2.Zero, Vector2.Zero, new Vector2(0f, scrollY), Buttons(), Buttons()));

        public static Input Clicked(MouseButton button, bool held) =>
            new(new KeyboardSnapshot(Keys(), Keys()), new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, Buttons(button), held ? Buttons(button) : Buttons()));

        public bool IsKeyDown(Key key) => this.Keyboard.IsKeyDown(key);

        public bool IsKeyPressed(Key key) => this.Keyboard.IsKeyPressed(key);

        public bool IsMouseButtonDown(MouseButton button) => this.Mouse.IsButtonDown(button);

        public bool IsMouseButtonPressed(MouseButton button) => this.Mouse.IsButtonPressed(button);

        private static MouseSnapshot IdleMouse() => new(Vector2.Zero, Vector2.Zero, Vector2.Zero, Buttons(), Buttons());

        private static bool[] Keys(params Key[] keys)
        {
            bool[] state = new bool[KeySlots];
            foreach (Key key in keys)
            {
                state[(int)key] = true;
            }

            return state;
        }

        private static bool[] Buttons(params MouseButton[] buttons)
        {
            bool[] state = new bool[ButtonSlots];
            foreach (MouseButton button in buttons)
            {
                state[(int)button] = true;
            }

            return state;
        }
    }
}
