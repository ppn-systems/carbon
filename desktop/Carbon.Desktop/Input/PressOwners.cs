// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Input;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Input;

/// <summary>
/// Whose a mouse press is, the one place that says so. For each button the first of these has it: a window or menu under
/// the pointer, a plate drawn over the world there, the action bound to the button, the button's own click. It is decided
/// when the button goes down and stands until it is let go. The side buttons are never the pointer's, and attack on the
/// left button is a click as well.
/// </summary>
internal sealed class PressOwners
{
    // Left, right and middle: InputButton and MouseButton number them alike.
    private const int PointerButtons = 3;

    private readonly Owner[] _owners = new Owner[PointerButtons];
    private readonly bool[] _held = new bool[PointerButtons];

    [Flags]
    private enum Owner : byte
    {
        Nobody = 0,
        Click = 1,
        Action = 2,
    }

    /// <summary>Says what of this frame's buttons is read; call it once a frame, before anyone reads input.</summary>
    /// <param name="mouse">The mouse this frame.</param>
    /// <param name="keys">The player's bindings.</param>
    /// <param name="place">What is under the pointer now.</param>
    public PressShare Decide(MouseSnapshot mouse, KeyBindings keys, PointerPlace place)
    {
        ArgumentNullException.ThrowIfNull(keys);
        int mutedClicks = 0;
        int mutedActions = 0;
        bool dismisses = false;
        for (int i = 0; i < PointerButtons; i++)
        {
            MouseButton button = (MouseButton)i;
            bool pressed = mouse.IsButtonPressed(button);
            if (pressed || !_held[i])
            {
                _owners[i] = OwnerOf((InputButton)i, keys.ActionOn((InputButton)i), place);
            }

            _held[i] = pressed || mouse.IsButtonDown(button);
            mutedClicks |= (_owners[i] & Owner.Click) == 0 ? 1 << i : 0;
            mutedActions |= (_owners[i] & Owner.Action) == 0 ? 1 << i : 0;
            dismisses |= i == (int)InputButton.Left && pressed && _owners[i] == Owner.Action &&
                place is PointerPlace.Open or PointerPlace.BesideWindow or PointerPlace.Radar;
        }

        return new PressShare((byte)mutedClicks, (byte)mutedActions, dismisses);
    }

    private static Owner OwnerOf(InputButton button, GameAction? action, PointerPlace place) => place switch
    {
        // Over a window the middle button keeps its action, which can close what it opened.
        PointerPlace.Window => button == InputButton.Middle && action is not null ? Owner.Action : Owner.Click,
        PointerPlace.MapWindow => action == GameAction.Ping ? Owner.Click | Owner.Action : Owner.Click,
        PointerPlace.Plate => OnPlate(button, action),
        PointerPlace.Slots => Owner.Click,
        PointerPlace.Radar => action == GameAction.Ping ? Owner.Action : OnPlate(button, action),
        PointerPlace.Open or PointerPlace.BesideWindow or _ => InTheOpen(button, action),
    };

    // A right press with no action still reaches the world's list, which puts an armed build tool away and stops there.
    private static Owner OnPlate(InputButton button, GameAction? action) =>
        button == InputButton.Right && action is not null ? Owner.Nobody : Owner.Click;

    private static Owner InTheOpen(InputButton button, GameAction? action)
    {
        if (action is null)
        {
            return Owner.Click;
        }

        return action == GameAction.Attack && button == InputButton.Left ? Owner.Click | Owner.Action : Owner.Action;
    }
}
