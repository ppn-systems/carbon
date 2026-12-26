// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Actions;

/// <summary>
/// What an act does to the one who makes it: it stands a resting player up and gives up protection (ADR-124 D3).
/// Called only under the world lock.
/// </summary>
internal sealed class PlayerRousing(SurvivalService survival, PlayerProtection protection)
{
    private readonly SurvivalService _survival = survival ?? throw new ArgumentNullException(nameof(survival));
    private readonly PlayerProtection _protection = protection ?? throw new ArgumentNullException(nameof(protection));

    public void Rouse(PlayerState state)
    {
        _survival.WakeLocked(state);
        _protection.EndLocked(state);
    }
}
