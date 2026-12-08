// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Networking.Replication;

/// <summary>
/// Coordinates active monster death animations and the recent-despawn race buffer behind one cohesive API
/// under the session's world lock (SRP / DDD).
/// </summary>
internal sealed class MonsterDeathTracker
{
    private readonly DyingMonsterBuffer _dying = new();
    private readonly RecentDespawnBuffer _recentDespawns = new();

    /// <summary>Records an active death collapse animation for a killed monster.</summary>
    public void RecordKilled(in RemoteEntityView view) => _dying.Add(in view);

    /// <summary>Temporarily stashes a monster despawn awaiting a potentially reordered lethal <c>CombatHit</c>.</summary>
    public void StashRecentDespawn(in RemoteEntityView view) => _recentDespawns.Add(in view);

    /// <summary>Looks up a recently despawned monster without consuming it (for non-lethal hit coordinates).</summary>
    public bool TryPeekRecentDespawn(ulong networkId, out RemoteEntityView view) => _recentDespawns.TryPeek(networkId, out view);

    /// <summary>Consumes a recently despawned monster and promotes it into an active death collapse.</summary>
    public bool TryPromoteRecentDespawnToKilled(ulong networkId, out RemoteEntityView view)
    {
        if (!_recentDespawns.TryTake(networkId, out view))
        {
            return false;
        }

        _dying.Add(in view);
        return true;
    }

    /// <summary>Advances death collapse timers and expires stale despawn entries.</summary>
    public void Advance(float dt)
    {
        _dying.Advance(dt);
        _recentDespawns.Advance(dt);
    }

    /// <summary>Copies active dying monster views for HUD/world rendering.</summary>
    public int CopyDyingTo(Span<DyingMonsterView> destination) => _dying.CopyTo(destination);

    /// <summary>Clears both dying animations and pending despawn entries (disconnect or zone transition).</summary>
    public void Clear()
    {
        _dying.Clear();
        _recentDespawns.Clear();
    }
}
