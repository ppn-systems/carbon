// Copyright (c) 2026 PPN Systems. All rights reserved.

using Silk.NET.Input;

namespace Carbon.Graphics.Windowing.Input;

/// <summary>A key that edits a line of text without typing a letter into it. Each value is its keyboard <see cref="Key"/>.</summary>
public enum EditingKey
{
    /// <summary>Deletes what is before the caret.</summary>
    Backspace = Key.Backspace,

    /// <summary>Deletes what is after the caret.</summary>
    Delete = Key.Delete,

    /// <summary>Moves the caret back.</summary>
    Left = Key.Left,

    /// <summary>Moves the caret on.</summary>
    Right = Key.Right,

    /// <summary>Moves the caret to the start.</summary>
    Home = Key.Home,

    /// <summary>Moves the caret to the end.</summary>
    End = Key.End,
}
