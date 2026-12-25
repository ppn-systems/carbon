// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Input;

/// <summary>What is under the pointer, as far as whose a press there is.</summary>
internal enum PointerPlace : byte
{
    /// <summary>The world, with no window open.</summary>
    Open,

    /// <summary>A plate drawn over the world.</summary>
    Plate,

    /// <summary>A plate that takes the right button itself: the hotbar, whose slots are moved with it.</summary>
    Slots,

    /// <summary>The radar, which a ping bound to a mouse button reaches.</summary>
    Radar,

    /// <summary>Beside an open window.</summary>
    BesideWindow,

    /// <summary>A window or menu.</summary>
    Window,

    /// <summary>The world map's window, which uses the middle button and is reached by a ping.</summary>
    MapWindow,
}
