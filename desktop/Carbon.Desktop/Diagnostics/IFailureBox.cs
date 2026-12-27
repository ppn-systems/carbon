// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Diagnostics;

/// <summary>Tells a player who has no console that the game did not start.</summary>
internal interface IFailureBox
{
    /// <summary>Shows <paramref name="text"/> and waits until the player closes it.</summary>
    void Show(string title, string text);
}
