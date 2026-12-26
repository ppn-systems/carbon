// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Players;
using Carbon.Contracts.Social;
using Carbon.Economy.Bounties;

namespace Carbon.Application.World.Bounties;

/// <summary>Counts a kill for the contracts of who made it, on the tick and without allocating.</summary>
internal sealed class BountyKillCounter(BountyProgressBook? book, BountyNotices notices)
{
    public void OnMonsterKilledLocked(PlayerState attacker, ushort archetypeId)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        if (book?.CountKill(attacker.SourceCharacter.Id, archetypeId) == BountyKill.Completed)
        {
            notices.QueueLocked(attacker.Session.ConnectionId, SystemNoticeKind.BountyReadyToClaim);
        }
    }
}
