// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Gameplay.Input.WorldPresses;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>One meaning a mouse button can have in the world.</summary>
internal interface IPressHandler
{
    /// <summary>Takes the press if it is this handler's own.</summary>
    /// <param name="press">The frame the button was pressed in.</param>
    /// <returns>Whether the press is taken, so that no later handler gets it.</returns>
    bool TryHandle(in WorldPress press);
}
