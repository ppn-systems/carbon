// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Interaction;

namespace Carbon.Desktop.Gameplay.Interaction;

/// <summary>Opens the window that serves an interaction, for the interact key and for a click.</summary>
internal interface IWindowOpener
{
    /// <summary>Opens the window of <paramref name="target"/>'s kind, at its NPC or tile.</summary>
    /// <param name="target">What is used.</param>
    /// <returns>Whether a window opened, or was asked for; <see langword="false"/> for a kind without a window.</returns>
    bool TryOpen(in InteractionTarget target);
}
