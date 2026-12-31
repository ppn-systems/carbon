// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Configuration.Input;

/// <summary>The five mouse buttons a binding can name, with the values of the windowing library.</summary>
public enum InputButton
{
    /// <summary>No button.</summary>
    Unknown = -1,

    /// <summary>The left button.</summary>
    Left = 0,

    /// <summary>The right button.</summary>
    Right = 1,

    /// <summary>The wheel button.</summary>
    Middle = 2,

    /// <summary>The first side button.</summary>
    Button4 = 3,

    /// <summary>The second side button.</summary>
    Button5 = 4,
}
