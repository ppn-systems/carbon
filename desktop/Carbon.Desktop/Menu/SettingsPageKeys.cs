// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Settings;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Menu;

/// <summary>
/// The keyboard on a settings page of the menu: Tab and the arrows walk the rows, Enter or Space takes the focused one,
/// Left and Right move a slider.
/// </summary>
internal sealed class SettingsPageKeys(SettingsModalWidget widget)
{
    /// <summary>Gets the focused row, or -1 before any key.</summary>
    public int Focus { get; private set; } = -1;

    public void Clear() => this.Focus = -1;

    /// <summary>The way Tab, Up and Down move a focus: 0 for none.</summary>
    public static int Step(KeyboardSnapshot kb)
    {
        bool shift = kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight);
        if (kb.IsKeyPressed(Key.Tab))
        {
            return shift ? -1 : 1;
        }

        return kb.IsKeyPressed(Key.Down) ? 1 : kb.IsKeyPressed(Key.Up) ? -1 : 0;
    }

    public static bool IsActivate(KeyboardSnapshot kb) =>
        kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter) || kb.IsKeyPressed(Key.Space);

    /// <summary>
    /// Takes a frame's keys; <see langword="true"/> when they were used. <paramref name="activated"/> is the row to click.
    /// </summary>
    public bool Take(KeyboardSnapshot kb, out int activated)
    {
        activated = -1;
        int step = Step(kb);
        if (step != 0)
        {
            int count = widget.Open.FocusCount;
            this.Focus = this.Focus < 0 ? (step > 0 ? 0 : count - 1) : (this.Focus + step + count) % count;
            return true;
        }

        if (this.Focus < 0)
        {
            return false;
        }

        if (widget.Open.IsSliderStop(this.Focus) || !IsActivate(kb))
        {
            return false;
        }

        activated = this.Focus;
        return true;
    }

    /// <summary>Gives an editing key to the focused row: Left and Right move a slider.</summary>
    public void Press(EditingKey key)
    {
        if (this.Focus >= 0)
        {
            _ = widget.Open.TakeKey(this.Focus, key);
        }
    }
}
