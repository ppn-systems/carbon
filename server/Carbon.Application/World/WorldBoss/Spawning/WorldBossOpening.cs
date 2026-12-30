// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Economy.WorldBoss;

namespace Carbon.Application.World.WorldBoss.Spawning;

/// <summary>
/// Opens the announced turn when its time has come: a called boss is paid for first and does not come unpaid (ADR-201). Call
/// under the world lock.
/// </summary>
internal sealed class WorldBossOpening(WorldBossFight fight, WorldBossHornBag bag, WorldBossRaise raise)
{
    public void OpenLocked(WorldBossTable table)
    {
        if (bag.TrySettleLocked(fight.Turn))
        {
            raise.RaiseLocked(table);
        }
        else
        {
            fight.Clear();
        }
    }
}
