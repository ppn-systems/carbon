// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Social.Parties;
using Carbon.Desktop.Abstractions.Configuration.Input;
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

    /// <summary>Reads this frame.</summary>
    /// <param name="input">The raw keyboard and mouse.</param>
    /// <param name="bindings">The player's bindings; the defaults when <see langword="null"/>.</param>
    /// <param name="share">What of the mouse buttons is read (<see cref="PressOwners"/>); all of it by default.</param>
    public static DesktopInputFrame Poll(IInputState input, KeyBindings? bindings = null, PressShare share = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        KeyBindings keys = bindings ?? s_defaults;
        KeyboardSnapshot keyboard = input.Keyboard;
        MouseSnapshot mouse = input.Mouse;
        bool shiftHeld = keyboard.IsKeyDown(Key.ShiftLeft) || keyboard.IsKeyDown(Key.ShiftRight);
        bool ctrlHeld = keyboard.IsKeyDown(Key.ControlLeft) || keyboard.IsKeyDown(Key.ControlRight);
        Reader read = new(keys, keyboard, mouse, ctrlHeld, share);
        InputBinding ping = keys[GameAction.Ping];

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
        byte? skillSlot = null;
        for (int i = 8; i >= 0; i--)
        {
            GameAction hotbar = GameAction.Hotbar1 + i;
            if (read.Pressed(hotbar))
            {
                numberSlot = (byte)i;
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
            LeftClickPressed: share.Clicks(InputButton.Left) && mouse.IsButtonPressed(MouseButton.Left),
            LeftMouseDown: share.Clicks(InputButton.Left) && mouse.IsButtonDown(MouseButton.Left),
            RightClickPressed: share.Clicks(InputButton.Right) && mouse.IsButtonPressed(MouseButton.Right),
            RightMouseDown: share.Clicks(InputButton.Right) && mouse.IsButtonDown(MouseButton.Right),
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
            CtrlHeld: ctrlHeld,
            AltHeld: keyboard.IsKeyDown(Key.AltLeft) || keyboard.IsKeyDown(Key.AltRight),
            ConfirmPressed: keyboard.IsKeyPressed(Key.Enter) || keyboard.IsKeyPressed(Key.KeypadEnter),
            ToggleRepairPressed: read.Pressed(GameAction.Repair),
            ToggleBuildPalettePressed: read.Pressed(GameAction.Build),
            RotateBlueprintPressed: read.Pressed(GameAction.Rotate),
            ToggleSocialPressed: read.Pressed(GameAction.Social),
            ChatUpPressed: keyboard.IsKeyPressed(Key.Up),
            ChatDownPressed: keyboard.IsKeyPressed(Key.Down),
            ChatTabPressed: keyboard.IsKeyPressed(Key.Tab),
            MiddleClickPressed: share.Clicks(InputButton.Middle) && mouse.IsButtonPressed(MouseButton.Middle),
            ToggleCodexPressed: read.Pressed(GameAction.Codex),
            TogglePetsPressed: read.Pressed(GameAction.Pets),
            ToggleQuestsPressed: read.Pressed(GameAction.Quests),
            InteractHeld: read.Down(GameAction.Interact),
            AttackPressed: read.Pressed(GameAction.Attack),
            AttackDown: read.Down(GameAction.Attack),
            ChatPressed: read.Pressed(GameAction.Chat),
            FullscreenPressed: read.Pressed(GameAction.Fullscreen),
            PingHeld: !ping.IsMouse && read.Down(GameAction.Ping),
            PingPressed: ping.IsMouse && read.Pressed(GameAction.Ping),
            PingKind: PingKindOf(ping, shiftHeld, ctrlHeld));
    }

    // ADR-122: a plain ping is go, with Shift danger, with Ctrl loot. A ping bound to Shift or Ctrl itself does not
    // count that key.
    private static PartyPingKind PingKindOf(InputBinding ping, bool shiftHeld, bool ctrlHeld) =>
        shiftHeld && ping.Key != InputKey.ShiftLeft ? PartyPingKind.Danger
        : ctrlHeld && ping.Key != InputKey.ControlLeft ? PartyPingKind.Loot
        : PartyPingKind.Go;

    // Reads one action's binding. A plain key gives way to a Ctrl binding of the
    // same key while Ctrl is held; the movement keys never do, so that a skill on Ctrl+W does not stop the walk.
    private readonly ref struct Reader(KeyBindings keys, KeyboardSnapshot keyboard, MouseSnapshot mouse, bool ctrlHeld, PressShare share)
    {
        private readonly PressShare _share = share;
        private readonly KeyboardSnapshot _keyboard = keyboard;
        private readonly MouseSnapshot _mouse = mouse;

        public bool Pressed(GameAction action)
        {
            InputBinding binding = keys[action];
            if (binding.IsMouse)
            {
                return _share.Acts(binding.Button) && _mouse.IsButtonPressed((MouseButton)binding.Button);
            }

            return this.Allows(action, binding) && this.KeyPressed(binding.Key);
        }

        public bool Down(GameAction action)
        {
            InputBinding binding = keys[action];
            if (binding.IsMouse)
            {
                return _share.Acts(binding.Button) && _mouse.IsButtonDown((MouseButton)binding.Button);
            }

            return this.Allows(action, binding) && (_keyboard.IsKeyDown((Key)binding.Key) || (Twin(binding.Key) is { } twin && _keyboard.IsKeyDown(twin)));
        }

        private bool Allows(GameAction action, InputBinding binding) => binding.Ctrl
            ? ctrlHeld
            : action <= GameAction.MoveRight || !(ctrlHeld && keys.HasCtrlBinding(binding.Key));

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
