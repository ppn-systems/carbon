// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Bouts;
using Carbon.Application.World.Players;
using Carbon.Combat.Statuses;

namespace Carbon.Application.World.Hosting;

/// <summary>What a damage pulse means for a fighter, whom the status system already hurt. Call under the world lock.</summary>
internal interface IBoutPulses
{
    void Settle(PlayerState state, BoutFighter fighter, in StatusPulseEvent pulse);
}
