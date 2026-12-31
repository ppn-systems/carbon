// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Steps;

namespace Carbon.Application.World.Needs;

/// <summary>
/// What an act does to the one who makes it: it stands a resting player up and gives up protection (ADR-124 D3).
/// Called only under the world lock.
/// </summary>
internal sealed class PlayerRousing(PlayerRest rest, PlayerProtection protection)
{
    private readonly PlayerRest _rest = rest ?? throw new ArgumentNullException(nameof(rest));
    private readonly PlayerProtection _protection = protection ?? throw new ArgumentNullException(nameof(protection));

    public void Rouse(PlayerState state)
    {
        _rest.WakeLocked(state);
        _protection.EndLocked(state);
    }
}
