// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>Whether the world is in its night, as a player's welcome tells it.</summary>
internal interface INightHours
{
    /// <summary>Gets whether it is night.</summary>
    bool IsNight { get; }
}
