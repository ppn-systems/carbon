// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;
using Carbon.Desktop.Hud.Settings;

namespace Carbon.Desktop.Input;

/// <summary>
/// Decodes raw keyboard and mouse state from <see cref="IInputState"/> into game actions.
/// </summary>
internal static class DesktopInputController
{
    public static DesktopInputFrame Poll(IInputState input, string[]? skillKeybinds = null)
    {
        ArgumentNullException.ThrowIfNull(input);

        KeyboardSnapshot keyboard = input.Keyboard;
        MouseSnapshot mouse = input.Mouse;

        Vector2 moveDir = Vector2.Zero;
        if (keyboard.IsKeyDown(Key.W) || keyboard.IsKeyDown(Key.Up))
        {
            moveDir.Y -= 1f;
        }

        if (keyboard.IsKeyDown(Key.S) || keyboard.IsKeyDown(Key.Down))
        {
            moveDir.Y += 1f;
        }

        if (keyboard.IsKeyDown(Key.A) || keyboard.IsKeyDown(Key.Left))
        {
            moveDir.X -= 1f;
        }

        if (keyboard.IsKeyDown(Key.D) || keyboard.IsKeyDown(Key.Right))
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

        byte? numberSlot = PollNumberKey(keyboard);
        byte? skillSlotPressed = PollOptionalSkillKeybind(keyboard, skillKeybinds);
        int scrollDelta = mouse.ScrollDelta.Y > 0.01f
            ? -1
            : (mouse.ScrollDelta.Y < -0.01f ? 1 : 0);

        bool shiftHeld = keyboard.IsKeyDown(Key.ShiftLeft) || keyboard.IsKeyDown(Key.ShiftRight);
        return new DesktopInputFrame(
            MoveDirection: moveDir,
            Sprint: shiftHeld,
            ZoomMultiplier: zoomMultiplier,
            JumpPressed: keyboard.IsKeyPressed(ControlBindings.Jump.Key),
            LeftClickPressed: mouse.IsButtonPressed(MouseButton.Left),
            LeftMouseDown: mouse.IsButtonDown(MouseButton.Left),
            RightClickPressed: mouse.IsButtonPressed(MouseButton.Right),
            RightMouseDown: mouse.IsButtonDown(MouseButton.Right),
            ShiftHeld: shiftHeld,
            ScrollSlotDelta: scrollDelta,
            MouseScreenPosition: mouse.Position,
            NumberSlotPressed: numberSlot,
            SkillSlotPressed: skillSlotPressed,
            ToggleInventoryPressed: keyboard.IsKeyPressed(ControlBindings.Inventory.Key),
            CycleTargetPressed: keyboard.IsKeyPressed(ControlBindings.LockTarget.Key),
            InteractOrPickupPressed: keyboard.IsKeyPressed(ControlBindings.Interact.Key),
            DropItemPressed: keyboard.IsKeyPressed(ControlBindings.Drop.Key),
            ToggleCraftPressed: keyboard.IsKeyPressed(ControlBindings.Craft.Key),
            ToggleForgePressed: keyboard.IsKeyPressed(ControlBindings.Forge.Key),
            ToggleMinimapPressed: keyboard.IsKeyPressed(ControlBindings.Map.Key),
            ToggleRestPressed: keyboard.IsKeyPressed(ControlBindings.Rest.Key),
            ToggleHudPressed: keyboard.IsKeyPressed(ControlBindings.HideHud.Key),
            HarvestPressed: keyboard.IsKeyPressed(ControlBindings.Harvest.Key),
            ToggleDoorPressed: keyboard.IsKeyPressed(ControlBindings.Door.Key),
            DemolishStructurePressed: keyboard.IsKeyPressed(ControlBindings.Demolish.Key),
            ToggleDebugPressed: keyboard.IsKeyPressed(Key.F3),
            ScreenshotPressed: keyboard.IsKeyPressed(ControlBindings.Screenshot.Key),
            EscapePressed: keyboard.IsKeyPressed(ControlBindings.Menu.Key),
            CtrlHeld: keyboard.IsKeyDown(Key.ControlLeft) || keyboard.IsKeyDown(Key.ControlRight),
            ConfirmPressed: keyboard.IsKeyPressed(ControlBindings.Confirm.Key) || keyboard.IsKeyPressed(Key.KeypadEnter),
            ToggleRepairPressed: keyboard.IsKeyPressed(ControlBindings.Repair.Key),
            ToggleBuildPalettePressed: keyboard.IsKeyPressed(ControlBindings.Build.Key),
            RotateBlueprintPressed: keyboard.IsKeyPressed(ControlBindings.Rotate.Key),
            BackspacePressed: keyboard.IsKeyPressed(Key.Backspace),
            BackspaceDown: keyboard.IsKeyDown(Key.Backspace),
            ToggleSocialPressed: keyboard.IsKeyPressed(ControlBindings.Social.Key),
            ChatUpPressed: keyboard.IsKeyPressed(Key.Up),
            ChatDownPressed: keyboard.IsKeyPressed(Key.Down),
            ChatTabPressed: keyboard.IsKeyPressed(Key.Tab),
            MiddleClickPressed: mouse.IsButtonPressed(MouseButton.Middle),
            ToggleCodexPressed: keyboard.IsKeyPressed(ControlBindings.Codex.Key),
            TogglePetsPressed: keyboard.IsKeyPressed(ControlBindings.Pets.Key),
            ToggleQuestsPressed: keyboard.IsKeyPressed(ControlBindings.Quests.Key),
            InteractHeld: keyboard.IsKeyDown(ControlBindings.Interact.Key),
            AltHeld: keyboard.IsKeyDown(Key.AltLeft) || keyboard.IsKeyDown(Key.AltRight));
    }

    private static byte? PollNumberKey(in KeyboardSnapshot keyboard)
    {
        if (keyboard.IsKeyPressed(Key.Number1) || keyboard.IsKeyPressed(Key.Keypad1))
        {
            return 0;
        }

        if (keyboard.IsKeyPressed(Key.Number2) || keyboard.IsKeyPressed(Key.Keypad2))
        {
            return 1;
        }

        if (keyboard.IsKeyPressed(Key.Number3) || keyboard.IsKeyPressed(Key.Keypad3))
        {
            return 2;
        }

        if (keyboard.IsKeyPressed(Key.Number4) || keyboard.IsKeyPressed(Key.Keypad4))
        {
            return 3;
        }

        if (keyboard.IsKeyPressed(Key.Number5) || keyboard.IsKeyPressed(Key.Keypad5))
        {
            return 4;
        }

        if (keyboard.IsKeyPressed(Key.Number6) || keyboard.IsKeyPressed(Key.Keypad6))
        {
            return 5;
        }

        if (keyboard.IsKeyPressed(Key.Number7) || keyboard.IsKeyPressed(Key.Keypad7))
        {
            return 6;
        }

        if (keyboard.IsKeyPressed(Key.Number8) || keyboard.IsKeyPressed(Key.Keypad8))
        {
            return 7;
        }

        if (keyboard.IsKeyPressed(Key.Number9) || keyboard.IsKeyPressed(Key.Keypad9))
        {
            return 8;
        }

        return null;
    }

    private static byte? PollOptionalSkillKeybind(KeyboardSnapshot keyboard, string[]? skillKeybinds)
    {
        if (skillKeybinds is null || skillKeybinds.Length == 0)
        {
            return null;
        }

        int count = Math.Min(skillKeybinds.Length, Carbon.Progression.Characters.CharacterProgressionState.MaxEquippedSkillSlots);
        for (int i = 0; i < count; i++)
        {
            string raw = skillKeybinds[i];
            if (!string.IsNullOrWhiteSpace(raw) &&
                Enum.TryParse<Key>(raw.Trim(), ignoreCase: true, out Key key) &&
                key != Key.Unknown &&
                keyboard.IsKeyPressed(key))
            {
                return (byte)i;
            }
        }

        return null;
    }
}
