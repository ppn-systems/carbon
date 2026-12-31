// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy.WorldBoss;

namespace Carbon.Application.World.WorldBoss.Spawning;

/// <summary>
/// The boss a horn calls (ADR-201): the horn sounds, a spot is looked for a step a tick, and then the boss is announced and the
/// horn owed. From the announcement on it is an ordinary turn. Call under the world lock.
/// </summary>
internal sealed class WorldBossCall(
    WorldTables tables,
    WorldBossFight fight,
    WorldBossSchedule schedule,
    WorldBossSpotSearch search,
    WorldBossHerald herald,
    WorldBossHornBag bag,
    TimeProvider time)
{
    private Guid? _blower;
    private ulong _connection;
    private long _searchKey;

    /// <summary>Gets whether a horn's spot is being looked for.</summary>
    public bool IsSearching => _blower is not null;

    /// <summary>Takes a horn blown in the open; the player is told what comes of it. The horn stays in the bag.</summary>
    public void TryBeginLocked(PlayerState state)
    {
        if (tables.WorldBoss is not { Settings: { } settings })
        {
            return;
        }

        ulong connection = state.Session.ConnectionId;
        if (_blower is not null || fight.Phase != WorldBossPhase.None)
        {
            herald.Tell(connection, SystemNoticeKind.WorldBossHornBusy);
            return;
        }

        long now = time.GetUtcNow().ToUnixTimeSeconds();
        if (WorldBossRules.IsScheduledSoon(settings, now))
        {
            long minutes = (WorldBossRules.SecondsToNextTurn(settings, now) + 59L) / 60L;
            herald.Tell(connection, SystemNoticeKind.WorldBossHornSoon, minutes.ToString(CultureInfo.InvariantCulture));
            return;
        }

        _blower = state.SourceCharacter.Id;
        _connection = connection;

        // A key of its own for every search: two in one second must not repeat the first one.
        _searchKey = Math.Max(now, _searchKey + 1L);
        search.Start(_searchKey);
        schedule.HoldPlaceLocked(settings, now);
        herald.Tell(connection, SystemNoticeKind.WorldBossHornSounded);
    }

    /// <summary>Every tick: a step of the search, and the announcement once the spot is found.</summary>
    public void StepLocked()
    {
        if (_blower is not { } blower)
        {
            return;
        }

        if (tables.WorldBoss is not { Settings: { } settings })
        {
            _blower = null;
            return;
        }

        // A scheduled boss came first.
        if (fight.Phase != WorldBossPhase.None)
        {
            this.GiveUp(SystemNoticeKind.WorldBossHornBusy);
            return;
        }

        if (!search.IsDone)
        {
            search.StepLocked(settings);
            return;
        }

        // Built on in the meantime, the search goes on.
        if (!search.IsStillClearLocked(settings))
        {
            return;
        }

        if (!search.Found)
        {
            this.GiveUp(SystemNoticeKind.WorldBossHornNoGround);
            return;
        }

        long now = time.GetUtcNow().ToUnixTimeSeconds();
        long appear = Math.Max(now + settings.CalledAnnounceSeconds, fight.Turn + 1L);
        _blower = null;
        if (!bag.Holds(blower))
        {
            herald.Tell(_connection, SystemNoticeKind.WorldBossHornGone);
        }
        else if (herald.TryAnnounce(herald.Called(settings, appear), search.Spot, appear, now))
        {
            bag.Owe(appear, blower, _connection);
        }
    }

    private void GiveUp(SystemNoticeKind why)
    {
        _blower = null;
        herald.Tell(_connection, why);
    }
}
