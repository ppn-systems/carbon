// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Replication.Messages.Combat;

namespace Carbon.Application.World.Replication;

/// <summary>Tells the players around of a hit and of a cast. Called only under the world lock.</summary>
internal sealed class CombatAnnouncer(OutboundTickBuffer outbound, Action<Vector2, List<ulong>> collectNearbyConnections)
{
    private readonly OutboundTickBuffer _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
    private readonly Action<Vector2, List<ulong>> _collectNearbyConnections =
        collectNearbyConnections ?? throw new ArgumentNullException(nameof(collectNearbyConnections));
    private readonly List<ulong> _recipients = new(64);

    /// <summary>Broadcasts a combat hit (or a heal, as negative damage) to the players near <paramref name="worldPos"/>.</summary>
    public void QueueCombatHit(
        Vector2 worldPos,
        ulong attackerNetId,
        ulong defenderNetId,
        float damage,
        float remainingHealth,
        bool isCritical,
        bool isKilled) =>
        this.QueueCombatHit(
            worldPos, new CombatHitSnapshot(attackerNetId, defenderNetId, damage, remainingHealth, isCritical, isKilled));

    /// <summary>Broadcasts a hit that says more than who hit whom, as the pulse of a status effect does.</summary>
    public void QueueCombatHit(Vector2 worldPos, in CombatHitSnapshot hit)
    {
        _collectNearbyConnections(worldPos, _recipients);
        if (_recipients.Count == 0)
        {
            return;
        }

        OutboundBatch pending = _outbound.Pending;
        (int offset, int count) = pending.AddRecipients(CollectionsMarshal.AsSpan(_recipients));
        pending.CombatHits.Add(new OutboundCombatHit(offset, count, hit));
    }

    /// <summary>Tells the players around of a lit charge (ADR-228 D10).</summary>
    public void QueueChargeLit(Vector2 from, Vector2 at, float reachTiles, ulong blastTick)
    {
        _collectNearbyConnections(at, _recipients);
        if (_recipients.Count == 0)
        {
            return;
        }

        OutboundBatch pending = _outbound.Pending;
        (int offset, int count) = pending.AddRecipients(CollectionsMarshal.AsSpan(_recipients));
        pending.ChargesLit.Add(new OutboundChargeLit(offset, count, new ChargeLitSnapshot(from.X, from.Y, at.X, at.Y, reachTiles, blastTick)));
    }

    /// <summary>Broadcasts a skill or projectile cast from <paramref name="origin"/> aimed along <paramref name="aimDir"/>.</summary>
    public void QueueSkillCast(Vector2 origin, Vector2 aimDir, ulong casterNetId, byte abilitySlot, byte skillRank = 1)
    {
        _collectNearbyConnections(origin, _recipients);
        if (_recipients.Count == 0)
        {
            return;
        }

        OutboundBatch pending = _outbound.Pending;
        (int offset, int count) = pending.AddRecipients(CollectionsMarshal.AsSpan(_recipients));
        pending.SkillCasts.Add(new OutboundSkillCast(
            offset,
            count,
            casterNetId,
            abilitySlot,
            origin.X + (aimDir.X * 64f),
            origin.Y + (aimDir.Y * 64f),
            skillRank));
    }
}
