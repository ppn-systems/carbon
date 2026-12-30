// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Players.Ports;

/// <summary>The rift run a character leaves behind for good. Call under the world lock.</summary>
internal interface IRiftAbandon
{
    /// <summary>Ends the character's part in the rift.</summary>
    void AbandonRiftLocked(Guid characterId);
}
