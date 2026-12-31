// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.WorldBoss.Rewards;

/// <summary>
/// A paid share of the event boss counts as a kill of the boss's kind, for the Codex and the contracts that name it
/// (ADR-102). Runs inside the world tick lock.
/// </summary>
internal sealed class BossKindCredit(CodexDiscoveries codex, BountyKillCounter bounties)
{
    /// <summary>Credits <paramref name="state"/> with a kill of <paramref name="archetype"/>.</summary>
    public void CountLocked(PlayerState state, ushort archetype)
    {
        codex.RecordMonsterKillLocked(state, archetype);
        bounties.OnMonsterKilledLocked(state, archetype);
    }
}
