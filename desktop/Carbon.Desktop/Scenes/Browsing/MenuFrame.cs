// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>What one frame hands the page of a menu: the keys, the pointer in canvas units and the clock.</summary>
internal readonly record struct MenuFrame(
    KeyboardSnapshot Keys,
    Vector2 Pointer,
    bool LeftDown,
    bool LeftPressed,
    float Wheel,
    float Dt,
    float Time)
{
    /// <summary>Gets whether Enter was pressed on either Enter key.</summary>
    public bool Enter => this.Keys.IsKeyPressed(Key.Enter) || this.Keys.IsKeyPressed(Key.KeypadEnter);

    /// <summary>Gets whether a key that activates the focused stop was pressed.</summary>
    public bool Activate => this.Enter || this.Keys.IsKeyPressed(Key.Space);

    /// <summary>Gets whether either Shift key is held.</summary>
    public bool Shift => this.Keys.IsKeyDown(Key.ShiftLeft) || this.Keys.IsKeyDown(Key.ShiftRight);
}
