// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Players.Ports;

/// <summary>The characters whose save is held.</summary>
internal interface ISaveHolds
{
    /// <summary>Gets whether the character's save is held.</summary>
    bool IsHeld(Guid characterId);

    /// <summary>Gets whether the character is held, or owed by another world.</summary>
    bool IsHeldOrOwedElsewhere(Guid characterId);
}
