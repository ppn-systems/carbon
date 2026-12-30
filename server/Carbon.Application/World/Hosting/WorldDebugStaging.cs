// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Threading;
using Carbon.Abstractions.Configuration;
using Carbon.Contracts.Common.Seasons;
using Carbon.Economy.Seasons;

namespace Carbon.Application.World.Hosting;

/// <summary>
/// Applies developer-only debug overrides and stages debug props, fields, and furnaces at boot (ADR-050, ADR-053), after
/// the stored state is loaded, so a debug start hour is put on the day that was kept (ADR-200 D4).
/// </summary>
internal sealed class WorldDebugStaging(Lock gate, DebugStart start, DebugScenery scenery, SharedWorldState shared)
{
    /// <summary>Applies developer-only overrides and returns a one-line summary for the boot log.</summary>
    public string Apply(WorldDebugOverrides overrides)
    {
        ArgumentNullException.ThrowIfNull(overrides);
        if (!overrides.IsActive)
        {
            return "none";
        }

        lock (gate)
        {
            (int spawnX, int spawnY, bool movesSpawn) = start.ApplyLocked(overrides);
            int staged = scenery.StageLocked(overrides, spawnX, spawnY);
            if (SeasonCodes.TryParse(overrides.Season, out SeasonKind forced))
            {
                shared.SeasonSwitch.Force(forced);
            }

            string spawnText = movesSpawn ? $"{spawnX},{spawnY}" : "default";
            string hourText = overrides.StartHour?.ToString("0.##", CultureInfo.InvariantCulture) ?? "default";
            return $"spawn={spawnText}, startHour={hourText}, startLevel={overrides.StartLevel?.ToString(CultureInfo.InvariantCulture) ?? "default"}, treeStages={staged}";
        }
    }
}
