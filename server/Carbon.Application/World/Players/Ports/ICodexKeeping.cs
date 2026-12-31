// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Players.Ports;

/// <summary>What the codex keeps of characters coming and going. Call under the world lock.</summary>
internal interface ICodexKeeping
{
    /// <summary>Tells the codex a character has entered.</summary>
    void OnPlayerEnteredLocked(Guid characterId);

    /// <summary>Saves what the leaving player has discovered.</summary>
    void OnPlayerRemovedLocked(PlayerState state);
}
