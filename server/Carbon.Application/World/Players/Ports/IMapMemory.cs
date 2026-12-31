// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Players.Ports;

/// <summary>What the server remembers of a character studying maps. Call under the world lock.</summary>
internal interface IMapMemory
{
    /// <summary>Forgets the character's searches.</summary>
    void ForgetLocked(Guid characterId);
}
