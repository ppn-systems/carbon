// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Input;

/// <summary>
/// Decodes raw keyboard and mouse state from <see cref="IInputState"/> into game actions.
/// </summary>
internal static class DesktopInputController
{
    private static readonly KeyBindings s_defaults = new();

    public static DesktopInputFrame Poll(IInputState input, KeyBindings? bindings = null)
    {
        ArgumentNullException.ThrowIfNull(input);

        KeyBindings keys = bindings ?? s_defaults;
        KeyboardSnapshot keyboard = input.Keyboard;
        MouseSnapshot mouse = input.Mouse;
        bool shiftHeld = keyboard.IsKeyDown(Key.ShiftLeft) || keyboard.IsKeyDown(Key.ShiftRight);
        Reader read = new(keys, keyboard, mouse, shiftHeld);

        // The arrow keys are a fixed second set.
        Vector2 moveDir = Vector2.Zero;
        if (read.Down(GameAction.MoveUp) || keyboard.IsKeyDown(Key.Up))
        {
            moveDir.Y -= 1f;
        }

        if (read.Down(GameAction.MoveDown) || keyboard.IsKeyDown(Key.Down))
        {
            moveDir.Y += 1f;
        }

        if (read.Down(GameAction.MoveLeft) || keyboard.IsKeyDown(Key.Left))
        {
            moveDir.X -= 1f;
        }

        if (read.Down(GameAction.MoveRight) || keyboard.IsKeyDown(Key.Right))
        {
            moveDir.X += 1f;
        }

        float? zoomMultiplier = null;
        if (keyboard.IsKeyDown(Key.Minus) || keyboard.IsKeyDown(Key.KeypadSubtract) || keyboard.IsKeyDown(Key.PageDown))
        {
            zoomMultiplier = 0.985f;
        }
        else if (keyboard.IsKeyDown(Key.Equal) || keyboard.IsKeyDown(Key.KeypadAdd) || keyboard.IsKeyDown(Key.PageUp))
        {
            zoomMultiplier = 1.015f;
        }

        byte? numberSlot = null;
        byte? shiftedNumberSlot = null;
        byte? skillSlot = null;
        for (int i = 8; i >= 0; i--)
        {
            GameAction hotbar = GameAction.Hotbar1 + i;
            if (read.Pressed(hotbar))
            {
                numberSlot = (byte)i;
            }

            if (shiftHeld && read.PressedIgnoringShift(hotbar))
            {
                shiftedNumberSlot = (byte)i;
            }

            if (read.Pressed(GameAction.Skill1 + i))
            {
                skillSlot = (byte)i;
            }
        }

        int scrollDelta = mouse.ScrollDelta.Y > 0.01f
            ? -1
            : (mouse.ScrollDelta.Y < -0.01f ? 1 : 0);

        return new DesktopInputFrame(
            MoveDirection: moveDir,
            Sprint: read.Down(GameAction.Sprint),
            ZoomMultiplier: zoomMultiplier,
            JumpPressed: read.Pressed(GameAction.Jump),
            LeftClickPressed: mouse.IsButtonPressed(MouseButton.Left),
            LeftMouseDown: mouse.IsButtonDown(MouseButton.Left),
            RightClickPressed: mouse.IsButtonPressed(MouseButton.Right),
            RightMouseDown: mouse.IsButtonDown(MouseButton.Right),
            ShiftHeld: shiftHeld,
            ScrollSlotDelta: scrollDelta,
            MouseScreenPosition: mouse.Position,
            NumberSlotPressed: numberSlot,
            SkillSlotPressed: skillSlot,
            ToggleInventoryPressed: read.Pressed(GameAction.Inventory),
            CycleTargetPressed: read.Pressed(GameAction.LockTarget),
            InteractOrPickupPressed: read.Pressed(GameAction.Interact),
            DropItemPressed: read.Pressed(GameAction.Drop),
            ToggleCraftPressed: read.Pressed(GameAction.Craft),
            ToggleForgePressed: read.Pressed(GameAction.Forge),
            ToggleMinimapPressed: read.Pressed(GameAction.Map),
            ToggleRestPressed: read.Pressed(GameAction.Rest),
            ToggleHudPressed: read.Pressed(GameAction.HideHud),
            HarvestPressed: read.Pressed(GameAction.Harvest),
            ToggleDoorPressed: read.Pressed(GameAction.Door),
            DemolishStructurePressed: read.Pressed(GameAction.Demolish),
            ToggleDebugPressed: keyboard.IsKeyPressed(Key.F3),
            ScreenshotPressed: read.Pressed(GameAction.Screenshot),
            EscapePressed: keyboard.IsKeyPressed(Key.Escape),
            CtrlHeld: keyboard.IsKeyDown(Key.ControlLeft) || keyboard.IsKeyDown(Key.ControlRight),
            ConfirmPressed: keyboard.IsKeyPressed(Key.Enter) || keyboard.IsKeyPressed(Key.KeypadEnter),
            ToggleRepairPressed: read.Pressed(GameAction.Repair),
            ToggleBuildPalettePressed: read.Pressed(GameAction.Build),
            RotateBlueprintPressed: read.Pressed(GameAction.Rotate),
            BackspacePressed: keyboard.IsKeyPressed(Key.Backspace),
            BackspaceDown: keyboard.IsKeyDown(Key.Backspace),
            ToggleSocialPressed: read.Pressed(GameAction.Social),
            ChatUpPressed: keyboard.IsKeyPressed(Key.Up),
            ChatDownPressed: keyboard.IsKeyPressed(Key.Down),
            ChatTabPressed: keyboard.IsKeyPressed(Key.Tab),
            MiddleClickPressed: mouse.IsButtonPressed(MouseButton.Middle) && !keys.Uses(InputButton.Middle),
            ToggleCodexPressed: read.Pressed(GameAction.Codex),
            TogglePetsPressed: read.Pressed(GameAction.Pets),
            ToggleQuestsPressed: read.Pressed(GameAction.Quests),
            InteractHeld: read.Down(GameAction.Interact),
            AttackPressed: read.Pressed(GameAction.Attack),
            AttackDown: read.Down(GameAction.Attack),
            ChatPressed: read.Pressed(GameAction.Chat),
            ShiftedNumberSlot: shiftedNumberSlot,
            MapBindingUsesShift: keys[GameAction.Map].Shift,
            RightButtonBound: keys.Uses(InputButton.Right));
    }

    // Reads one action's binding. A plain key gives way to a Shift binding of the same key while Shift is held.
    private readonly ref struct Reader(KeyBindings keys, KeyboardSnapshot keyboard, MouseSnapshot mouse, bool shiftHeld)
    {
        private readonly KeyboardSnapshot _keyboard = keyboard;
        private readonly MouseSnapshot _mouse = mouse;

        public bool Pressed(GameAction action)
        {
            InputBinding binding = keys[action];
            if (binding.IsMouse)
            {
                return _mouse.IsButtonPressed((MouseButton)binding.Button);
            }

            return this.Allows(binding) && this.KeyPressed(binding.Key);
        }

        public bool Down(GameAction action)
        {
            InputBinding binding = keys[action];
            if (binding.IsMouse)
            {
                return _mouse.IsButtonDown((MouseButton)binding.Button);
            }

            return this.Allows(binding) && (_keyboard.IsKeyDown((Key)binding.Key) || (Twin(binding.Key) is { } twin && _keyboard.IsKeyDown(twin)));
        }

        // The hotbar key itself, whatever Shift+key is bound to: the creative catalog takes a whole stack with it.
        public bool PressedIgnoringShift(GameAction action)
        {
            InputBinding binding = keys[action];
            return !binding.IsMouse && !binding.Shift && this.KeyPressed(binding.Key);
        }

        private bool Allows(InputBinding binding) => binding.Shift ? shiftHeld : !(shiftHeld && keys.HasShiftBinding(binding.Key));

        private bool KeyPressed(InputKey key) => _keyboard.IsKeyPressed((Key)key) || (Twin(key) is { } twin && _keyboard.IsKeyPressed(twin));

        // The second physical key of a binding: the right modifier, or the number-pad digit.
        private static Key? Twin(InputKey key)
        {
            if (key == InputKey.ShiftLeft)
            {
                return Key.ShiftRight;
            }

            if (key == InputKey.ControlLeft)
            {
                return Key.ControlRight;
            }

            if (key == InputKey.AltLeft)
            {
                return Key.AltRight;
            }

            return key is >= InputKey.Number0 and <= InputKey.Number9 ? Key.Keypad0 + (key - InputKey.Number0) : null;
        }
    }
}
