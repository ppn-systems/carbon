// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Windowing.Input;

namespace Carbon.Desktop.Hud.Common;

/// <summary>What a slider among a window's focus stops is told when an editing key is pressed on it.</summary>
internal interface IFocusSlider
{
    /// <summary>
    /// Gives an editing key to keyboard stop <paramref name="index"/>: Left and Right move a slider a step and save.
    /// <see langword="true"/> when something changed.
    /// </summary>
    bool TakeKey(int index, EditingKey key);
}
