// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Ui.Controls;

namespace Carbon.Desktop.Scenes.Menus;

/// <summary>The pointer over the rows of a menu list: which one is under it, which one was clicked, and their sounds.</summary>
internal sealed class MenuRowPointer
{
    /// <summary>Gets the row under the pointer, or -1.</summary>
    public int Hovered { get; private set; } = -1;

    /// <summary>Follows the pointer and returns the row clicked this frame, or -1.</summary>
    public int Update(UiRowList rows, Vector2 pointer, bool leftPressed, IUiSoundSink? sounds)
    {
        int hovered = rows.TryHit(pointer, out int at) ? at : -1;
        if (hovered >= 0 && hovered != this.Hovered)
        {
            sounds?.Hover();
        }

        this.Hovered = hovered;
        if (hovered < 0 || !leftPressed)
        {
            return -1;
        }

        sounds?.Click();
        return hovered;
    }

    /// <summary>Forgets the row, while the rows do not take the pointer.</summary>
    public void Clear() => this.Hovered = -1;
}
