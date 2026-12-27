// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Application.World.Entropy;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Contracts.Social.Notices;
using Carbon.Creatures.Definitions;
using Carbon.Economy.WorldBoss;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.WorldBoss;

/// <summary>
/// Which turn comes next and when it is announced. The schedule reads the wall clock and the secret key, so it needs no
/// storage; a restart drops the running turn, and nothing about a turn leaves the server before its announcement. Call under
/// the world lock.
/// </summary>
internal sealed class WorldBossSchedule(
    WorldBossFight fight,
    WorldBossSpotSearch search,
    WorldBossAnnouncements announcements,
    GameplayEntropy entropy,
    MonsterCatalog creatureCatalog,
    ILogger logger)
{
    // The spot is looked for this long before the announcement.
    private const int SearchLeadSeconds = 120;

    /// <summary>Gets whether the spot of the next turn is being looked for.</summary>
    public bool IsSearching => fight.Phase == WorldBossPhase.None && search.Turn > fight.Turn && !search.IsDone;

    public void StepSearchLocked(WorldBossDocument settings)
    {
        if (this.IsSearching)
        {
            search.StepLocked(settings);
        }
    }

    /// <summary>Once a second while no turn is shown: starts the search of the next one and announces it when due.</summary>
    public void StepSecondLocked(WorldBossTable table, long now)
    {
        WorldBossDocument settings = table.Settings;
        long turn = WorldBossRules.NextTurn(now, settings.PeriodSeconds);
        long appear = turn * settings.PeriodSeconds;
        if (turn <= fight.Turn || appear - now > settings.AnnounceSeconds + SearchLeadSeconds)
        {
            return;
        }

        search.Start(turn);

        // A search still running here (a restart inside the window) announces as soon as it ends.
        if (search.IsDone && appear - now <= settings.AnnounceSeconds)
        {
            this.AnnounceLocked(table, turn, appear, now);
        }
    }

    private void AnnounceLocked(WorldBossTable table, long turn, long appear, long now)
    {
        if (!search.IsStillClearLocked(table.Settings))
        {
            return;
        }

        string monster = table.Settings.Species[WorldBossRules.PickSpecies(entropy.WorldBossKey, turn, table.Settings.Species.Count)].Monster;
        if (!creatureCatalog.TryGetIndex(monster, out ushort index) || !search.Found)
        {
            fight.Skip(turn);
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning("World boss turn {Turn} skipped: no valid spot for {Monster}.", turn, monster);
            }

            return;
        }

        // The id, never the place in the list: the list may be reloaded before the turn is over.
        fight.Announce(turn, monster, creatureCatalog.GetDefinition(index).ArchetypeId, search.Spot, appear);
        announcements.Add(
            SystemNoticeKind.WorldBossAnnounced,
            [
                monster,
                search.Tile.X.ToString(CultureInfo.InvariantCulture),
                search.Tile.Y.ToString(CultureInfo.InvariantCulture),
                Math.Max(1L, (appear - now + 59L) / 60L).ToString(CultureInfo.InvariantCulture),
            ]);
    }
}
