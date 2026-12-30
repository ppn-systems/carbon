// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Players.Ports;

/// <summary>The tower run a character leaves behind for good. Call under the world lock.</summary>
internal interface ITowerAbandon
{
    /// <summary>Ends the character's run in the tower.</summary>
    void AbandonTowerRunLocked(Guid characterId);
}
