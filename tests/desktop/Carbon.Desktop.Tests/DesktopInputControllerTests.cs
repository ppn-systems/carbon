// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Input;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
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
    public void Poll_EveryListedSingleKeyBinding_TriggersItsAction()
    {
        (ControlBinding Binding, Func<DesktopInputFrame, bool> Fired)[] rows =
        [
            (ControlBindings.Jump, f => f.JumpPressed),
            (ControlBindings.LockTarget, f => f.CycleTargetPressed),
            (ControlBindings.Interact, f => f.InteractOrPickupPressed),
            (ControlBindings.Harvest, f => f.HarvestPressed),
            (ControlBindings.Door, f => f.ToggleDoorPressed),
            (ControlBindings.Drop, f => f.DropItemPressed),
            (ControlBindings.Rest, f => f.ToggleRestPressed),
            (ControlBindings.Confirm, f => f.ConfirmPressed),
            (ControlBindings.Inventory, f => f.ToggleInventoryPressed),
            (ControlBindings.Craft, f => f.ToggleCraftPressed),
            (ControlBindings.Forge, f => f.ToggleForgePressed),
            (ControlBindings.Repair, f => f.ToggleRepairPressed),
            (ControlBindings.Build, f => f.ToggleBuildPalettePressed),
            (ControlBindings.Rotate, f => f.RotateBlueprintPressed),
            (ControlBindings.Demolish, f => f.DemolishStructurePressed),
            (ControlBindings.Social, f => f.ToggleSocialPressed),
            (ControlBindings.Map, f => f.ToggleMinimapPressed),
            (ControlBindings.Codex, f => f.ToggleCodexPressed),
            (ControlBindings.Pets, f => f.TogglePetsPressed),
            (ControlBindings.HideHud, f => f.ToggleHudPressed),
            (ControlBindings.Screenshot, f => f.ScreenshotPressed),
            (ControlBindings.Menu, f => f.EscapePressed),
        ];

        foreach ((ControlBinding binding, Func<DesktopInputFrame, bool> fired) in rows)
        {
            fired(DesktopInputController.Poll(Input.Pressed(binding.Key))).Should().BeTrue($"the Controls page lists {binding.KeyLabel} for {binding.ActionLabel}");
        }
    }

    [Fact]
    public void ControlsPage_EveryRow_IsInsideTheCardAndAboveTheDoneButton()
    {
        (float ox, float oy, float width, _) = SettingsModalLayout.Frame(SettingsPage.Controls, 1280, 720);
        RectangleF done = SettingsModalLayout.GetDoneButtonRect(ox, oy, width, SettingsPage.Controls);
        float cardBottom = oy + 52f + SettingsModalLayout.ControlsCardHeight;

        foreach (int rows in new[] { ControlBindings.Gameplay.Length, ControlBindings.Menus.Length })
        {
            RectangleF last = SettingsModalLayout.GetControlCapRect(ox, oy, 68f, rows - 1, rows);
            last.Bottom.Should().BeLessThanOrEqualTo(cardBottom, $"a column of {rows} rows fits the card");
            last.Bottom.Should().BeLessThan(done.Y, "the Done button must cover no binding");
        }
    }

    [Fact]
    public void ControlBindings_ControlsPage_ListsEverySingleKeyOnce()
    {
        ControlBinding[] all = [.. ControlBindings.Gameplay, .. ControlBindings.Menus];
        Key[] keys = [.. all.Where(b => b.Key != Key.Unknown).Select(b => b.Key)];
        keys.Should().OnlyHaveUniqueItems("one key, one row");
        keys.Should().Contain([Key.E, Key.F, Key.G, Key.V, Key.U, Key.N, Key.X, Key.Z, Key.R, Key.F1, Key.F12, Key.Slash], "every bound key is discoverable on the Controls page");
        ControlBindings.Inventory.Key.Should().Be(Key.E);
        ControlBindings.Interact.Key.Should().Be(Key.F);
        ControlBindings.Harvest.Key.Should().Be(Key.G);
        ControlBindings.Door.Key.Should().Be(Key.V);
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

        public event Action? BackspaceTyped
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
