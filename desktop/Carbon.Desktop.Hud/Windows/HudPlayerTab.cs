// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Abstractions.Session;
using System.Numerics;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>One tab of the player window: the window draws, hit-tests and focuses through the active one.</summary>
public abstract class HudPlayerTab
{
    internal virtual int FocusPage => 0;

    internal abstract void Render(in HudWindowFrame frame);

    internal abstract bool HitCloseButton(Vector2 mouse, int width, int height);

    internal abstract bool Contains(Vector2 mouse, int width, int height);

    internal abstract void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height);

    /// <summary>Gets the field of the window that typed letters go to while it has the focus, or <see langword="null"/>.</summary>
    internal virtual TextFieldBuffer? TextField => null;

    /// <summary>Takes a wheel turn over the open window; returns whether it used it.</summary>
    internal virtual bool HandleWheel(in HudPointer pointer, int notches) => false;

    /// <summary>Follows the pointer while the left button is held, for a scrollbar or a slider.</summary>
    internal virtual void HandleDrag(in HudPointer pointer)
    {
    }

    /// <summary>Takes Enter.</summary>
    internal virtual void HandleConfirm(in HudPointer pointer)
    {
    }

    /// <summary>Takes Tab while a field of the window is typed in.</summary>
    internal virtual void CycleTextFields()
    {
    }

    /// <summary>Handles a click on the open tab; the point and the size are in canvas units.</summary>
    internal virtual bool HandlePointer(in HudPointer pointer) => false;
}
