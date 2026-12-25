// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>One frame of input as a join card reads it.</summary>
internal readonly record struct JoinCardInput(
    Vector2 Pointer, bool LeftDown, bool LeftPressed, float Dt, bool Enter, bool Space, bool CapsLockOn)
{
    /// <summary>Gets whether a key that presses the focused control went down.</summary>
    public bool Activate => this.Enter || this.Space;

    public static JoinCardInput Read(
        in KeyboardSnapshot keyboard, in MouseSnapshot mouse, Vector2 pointer, float dt, bool capsLockOn) => new(
        pointer,
        mouse.IsButtonDown(MouseButton.Left),
        mouse.IsButtonPressed(MouseButton.Left),
        dt,
        keyboard.IsKeyPressed(Key.Enter) || keyboard.IsKeyPressed(Key.KeypadEnter),
        keyboard.IsKeyPressed(Key.Space),
        capsLockOn);
}
