// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Economy.WorldBoss;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.WorldBoss.Spawning;

/// <summary>
/// Which scheduled turn comes next and when it is announced. The schedule reads the wall clock and the secret key, so it needs
/// no storage; a restart drops the running turn, and nothing about a turn leaves the server before its announcement. A turn a
/// called boss stands in the way of comes after it (ADR-201). Call under the world lock.
/// </summary>
internal sealed class WorldBossSchedule(WorldBossFight fight, WorldBossSpotSearch search, WorldBossHerald herald, ILogger logger)
{
    // The spot is looked for this long before the announcement.
    private const int SearchLeadSeconds = 120;

    private long? _owed;
    private long _searchedFor = long.MinValue;

    /// <summary>Gets whether the spot of the next turn is being looked for.</summary>
    public bool IsSearching => fight.Phase == WorldBossPhase.None && _searchedFor > fight.Turn && !search.IsDone;

    public void StepSearchLocked(WorldBossDocument settings)
    {
        if (this.IsSearching)
        {
            search.StepLocked(settings);
        }
    }

    /// <summary>Keeps the turn after <paramref name="now"/> owed, so that a boss in its way only delays it.</summary>
    public void HoldPlaceLocked(WorldBossDocument settings, long now) =>
        _owed = WorldBossRules.NextTurn(now, settings.PeriodSeconds);

    /// <summary>Once a second while no turn is shown: starts the search of the next one and announces it when due.</summary>
    public void StepSecondLocked(WorldBossTable table, long now)
    {
        WorldBossDocument settings = table.Settings;
        if (_owed is { } held && ((held * settings.PeriodSeconds) <= fight.Turn || now >= (held * settings.PeriodSeconds) + settings.DurationSeconds))
        {
            _owed = null;
        }

        long slot = _owed ?? WorldBossRules.NextTurn(now, settings.PeriodSeconds);
        long due = slot * settings.PeriodSeconds;
        if (due <= fight.Turn || due - now > settings.AnnounceSeconds + SearchLeadSeconds)
        {
            return;
        }

        _searchedFor = due;
        search.Start(slot);

        // A search still running here (a restart inside the window) announces as soon as it ends.
        if (search.IsDone && due - now <= settings.AnnounceSeconds)
        {
            // A turn that was held back keeps at least the warning of a called boss.
            long appear = _owed is null ? due : Math.Max(due, now + settings.CalledAnnounceSeconds);
            this.AnnounceLocked(table, slot, due, appear, now);
        }
    }

    private void AnnounceLocked(WorldBossTable table, long slot, long due, long appear, long now)
    {
        if (!search.IsStillClearLocked(table.Settings))
        {
            return;
        }

        _owed = null;
        string monster = herald.Scheduled(table.Settings, slot);
        if (!search.Found || !herald.TryAnnounce(monster, search.Spot, appear, now))
        {
            fight.Skip(due);
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("World boss turn {Turn} skipped: no valid spot for {Monster}.", slot, monster);
            }
        }
    }
}
