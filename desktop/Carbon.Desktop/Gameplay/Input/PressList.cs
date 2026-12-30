// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Gameplay.Input.WorldPresses;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>The handlers of one button, in the order they are asked: the first that takes the press ends the list.</summary>
internal sealed class PressList(params IPressHandler[] handlers)
{
    private readonly IPressHandler[] _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));

    /// <summary>Offers the press to the handlers in order.</summary>
    /// <returns>Whether one of them took it.</returns>
    public bool Offer(in WorldPress press)
    {
        foreach (IPressHandler handler in _handlers)
        {
            if (handler.TryHandle(in press))
            {
                return true;
            }
        }

        return false;
    }
}
