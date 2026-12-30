// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players.Activities;

namespace Carbon.Application.World.Players.Ports;

/// <summary>The treasure hunts that are being run. Call under the world lock.</summary>
internal interface IHuntsUnderway
{
    /// <summary>Gets the character's hunt, if one is running.</summary>
    TreasureHunt? Find(Guid characterId);

    /// <summary>Takes the character's hunt out of the world.</summary>
    void LeaveLocked(Guid characterId);
}
