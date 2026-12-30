// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>The codex a welcomed player is still waiting for.</summary>
internal interface ICodexHydration
{
    /// <summary>Starts reading the player's codex.</summary>
    void StartHydration(PlayerState player);
}
