// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Windowing.Input;

namespace Carbon.Graphics.Windowing.Abstractions;

/// <summary>
/// Defines the contract for polling and querying keyboard, mouse, and text character input states.
/// </summary>
public interface IInputState
{
    /// <summary>
    /// Gets the current frame keyboard snapshot.
    /// </summary>
    KeyboardSnapshot Keyboard { get; }

    /// <summary>
    /// Gets the current frame mouse snapshot.
    /// </summary>
    MouseSnapshot Mouse { get; }

    /// <summary>
    /// Occurs when a printable text character is received from the operating system (for text box input).
    /// </summary>
    event Action<char>? CharacterReceived;
}
