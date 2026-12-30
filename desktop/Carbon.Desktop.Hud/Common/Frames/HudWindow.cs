// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Hud.Common.Frames;

/// <summary>
/// One window of the HUD: what it draws, where its close button and its surface are, which controls take the keyboard focus
/// and what a click does. It owns what only it shows; whether it is open is the <see cref="HudWindowRegistry"/>'s to say.
/// </summary>
public abstract class HudWindow
{
    private HudWindowRegistry? _registry;

    /// <summary>Gets whether the window is open.</summary>
    public bool IsOpen => _registry?.IsOpen(this) == true;

    /// <summary>Gets whether a text box of the open window has the keyboard.</summary>
    public virtual bool IsCapturingText => false;

    /// <summary>Gets the registry the window is in.</summary>
    internal HudWindowRegistry Registry => _registry ?? throw new InvalidOperationException($"{this.GetType().Name} is not registered.");

    /// <summary>Gets the window's place among the registered ones, from 1.</summary>
    internal int Ordinal { get; private set; }

    /// <summary>Gets whether the window stands over another one instead of taking its place.</summary>
    internal virtual bool StaysAbove => false;

    /// <summary>Gets whether a view the server sends late may not take this window's place: closing it ends a player trade.</summary>
    internal virtual bool HoldsItsPlace => false;

    /// <summary>Gets whether a stack of this window hangs on the pointer.</summary>
    internal virtual bool IsCarryingStack => false;

    /// <summary>
    /// Gets whether the window's whole input is its left clicks, given to <see cref="HandlePointer"/>; the others hear the
    /// held pointer, the right button, Enter and Tab too.
    /// </summary>
    internal virtual bool TakesPointerOnly => false;

    internal void Join(HudWindowRegistry registry, int ordinal)
    {
        if (_registry is not null)
        {
            throw new InvalidOperationException($"{this.GetType().Name} is registered twice.");
        }

        _registry = registry;
        this.Ordinal = ordinal;
    }

    /// <summary>Follows the registry opening the window.</summary>
    internal virtual void OnOpened()
    {
    }

    /// <summary>Puts away what belongs to the open window; what it showed stays until <see cref="OnFadeEnded"/>.</summary>
    internal virtual void OnClosed()
    {
    }

    /// <summary>Follows another window taking a place under this one.</summary>
    internal virtual void OnAnotherOpened()
    {
    }

    /// <summary>Forgets what a closed window showed: its closing animation is over.</summary>
    internal virtual void OnFadeEnded()
    {
    }

    /// <summary>Gets whether the window takes input in a solo world: one only a server fills has none there.</summary>
    internal virtual bool ServesSoloWorld => true;

    /// <summary>
    /// Takes Escape for a field or a question that goes before anything of the HUD closes; returns whether it used it.
    /// </summary>
    internal virtual bool TryEscapeBeforeDetails() => false;

    /// <summary>
    /// Takes Escape for what closes after the HUD's open details and before the window itself; returns whether it used it.
    /// </summary>
    internal virtual bool HandleEscape(IWorldSession session) => false;

    /// <summary>Gets a number that changes when another tab, page or dialog of the window is on top, so focus does not carry over.</summary>
    internal virtual int FocusPage => 0;

    internal abstract void Render(in HudWindowFrame frame);

    /// <summary>Follows the world once a frame, open or not.</summary>
    internal virtual void Sync(IWorldSession session, float dt)
    {
    }

    /// <summary>
    /// Lets go of what the server holds open for the window, at once and without opening it: the dead hold no window.
    /// </summary>
    internal virtual void LetGo(IWorldSession session)
    {
    }

    /// <summary>Gets whether the window's station is still within reach; a window opened at none always is.</summary>
    internal virtual bool StaysOpen(IWorldSession session) => true;

    /// <summary>
    /// Takes a frame's input while the window is on top; the point and the size are in canvas units. A window that does not
    /// override it hears of its clicks, the held pointer, Enter and Tab one by one.
    /// </summary>
    internal virtual void HandleInput(IWorldSession session, in HudWindowInput input)
    {
        if (this.TakesPointerOnly)
        {
            if (input.LeftPressed)
            {
                _ = this.HandlePointer(session, in input);
            }

            return;
        }

        if (input.Tab && this.TextField is { IsFocused: true })
        {
            this.CycleTextFields();
        }

        if (input.Confirm)
        {
            this.HandleConfirm(session, in input);
        }

        if (input.LeftPressed)
        {
            _ = this.HandlePointer(session, in input);
        }
        else if (input.LeftHeld)
        {
            this.HandleDrag(session, in input);
        }

        if (input.RightPressed)
        {
            HudWindowInput right = input with { Button = HudMouseButton.Right };
            _ = this.HandlePointer(session, in right);
        }
    }

    internal virtual bool HitCloseButton(Vector2 mouse, int width, int height) => false;

    internal virtual bool Contains(Vector2 mouse, int width, int height) => false;

    internal virtual void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
    }

    /// <summary>Gets where Enter clicks, in canvas units, in a dialog that has no focus.</summary>
    internal virtual bool TryGetDefaultConfirm(int width, int height, out Vector2 point)
    {
        point = default;
        return false;
    }

    /// <summary>Handles a left click on the open window; the point and the size are in canvas units.</summary>
    internal virtual bool HandlePointer(IWorldSession session, in HudWindowInput pointer) => false;

    /// <summary>Gets the field of the window that typed letters go to while it has the focus, or <see langword="null"/>.</summary>
    internal virtual TextFieldBuffer? TextField => null;

    /// <summary>Gets whether typed letters and editing keys are the window's now, not the chat line's.</summary>
    internal virtual bool TakesText => this.TextField is { IsFocused: true };

    /// <summary>Takes a typed letter while the window takes text.</summary>
    internal virtual void TypeChar(char ch) => _ = this.TextField?.AppendChar(ch);

    /// <summary>Takes an editing key while the window takes text; a window's field takes Backspace only.</summary>
    internal virtual void PressTextKey(EditingKeyPress press)
    {
        if (press.Key == EditingKey.Backspace)
        {
            _ = this.TextField?.Backspace();
        }
    }

    /// <summary>Blinks the caret of the field typed in.</summary>
    internal virtual void StepText(float dt) => this.TextField?.Step(dt);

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
}
