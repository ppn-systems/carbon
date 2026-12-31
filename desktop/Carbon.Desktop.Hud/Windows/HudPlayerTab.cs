// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Ui.Controls.Text;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>One tab of the player window: the window draws, hit-tests and focuses through the active one.</summary>
public abstract class HudPlayerTab
{
    /// <summary>Gets or sets the window the tab is in.</summary>
    internal PlayerWindow? Window { get; set; }

    /// <summary>Gets which tab this is.</summary>
    internal abstract PlayerModalTab Tab { get; }

    /// <summary>Gets whether the tab is on screen.</summary>
    internal bool IsShowing => this.Window is { IsOpen: true } window && window.ActiveTab == this.Tab;

    /// <summary>Gets whether a text box of the tab has the keyboard.</summary>
    internal virtual bool IsCapturingText => false;

    internal virtual int FocusPage => 0;

    /// <summary>Hears that the window made this the tab it shows.</summary>
    internal virtual void OnActivated()
    {
    }

    internal abstract void Render(in HudWindowFrame frame);

    internal abstract bool HitCloseButton(Vector2 mouse, int width, int height);

    internal abstract bool Contains(Vector2 mouse, int width, int height);

    internal abstract void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height);

    /// <summary>Gets the field of the window that typed letters go to while it has the focus, or <see langword="null"/>.</summary>
    internal virtual TextFieldBuffer? TextField => null;

    /// <summary>Takes a wheel turn over the open window; returns whether it used it.</summary>
    internal virtual bool HandleWheel(IWorldSession session, in HudWindowInput pointer, int notches) => false;

    /// <summary>Follows the pointer while the left button is held, for a scrollbar or a slider.</summary>
    internal virtual void HandleDrag(IWorldSession session, in HudWindowInput pointer)
    {
    }

    /// <summary>Takes Enter.</summary>
    internal virtual void HandleConfirm(IWorldSession session, in HudWindowInput pointer)
    {
    }

    /// <summary>Takes Tab while a field of the window is typed in.</summary>
    internal virtual void CycleTextFields()
    {
    }

    /// <summary>Handles a click on the open tab; the point and the size are in canvas units.</summary>
    internal virtual bool HandlePointer(IWorldSession session, in HudWindowInput pointer) => false;
}
