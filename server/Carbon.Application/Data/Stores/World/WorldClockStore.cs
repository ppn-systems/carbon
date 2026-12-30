// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.Data.Tables.World;
using Carbon.Contracts.Maps.Environment;
using Carbon.Maps.Days;

namespace Carbon.Application.Data.Stores.World;

/// <summary>Kept world clocks over <c>Nalix.Database</c> (table <c>world_clocks</c>, ADR-200).</summary>
public sealed class WorldClockStore
{
    private readonly CarbonDatabase _database;

    internal WorldClockStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads the saved clock state for <paramref name="worldId"/>.</summary>
    public Task<WorldClockState?> LoadAsync(string worldId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_database.Read<string, WorldClockState?>(worldId, static (snap, id) =>
            snap.TryFindByKey<string, WorldClock>(id, out WorldClock row)
                ? new WorldClockState(
                    row.TimeMs,
                    row.Frozen,
                    row.FrozenHour,
                    new BloodMoonMemory(
                        row.MoonEvaluatedDay,
                        row.MoonScheduledDay,
                        row.MoonLastDay,
                        row.MoonCalled,
                        (NightEventKind)row.NightEvent,
                        (NightEventPhase)row.NightPhase),
                    (WeatherKind)row.Weather,
                    row.WeatherLeftSeconds)
                : null));
    }

    /// <summary>Upserts the clock state for <paramref name="worldId"/>.</summary>
    public Task SaveAsync(string worldId, WorldClockState state, CancellationToken ct = default) =>
        _database.WriteAsync("world_clocks", "UPSERT", (worldId, state), static (tx, input) =>
        {
            BloodMoonMemory moon = input.state.BloodMoon;
            tx.Table<string, WorldClock>().Upsert(new WorldClock
            {
                WorldId = input.worldId,
                TimeMs = input.state.TimeMilliseconds,
                Frozen = input.state.IsTimeFrozen,
                FrozenHour = input.state.FrozenHour,
                MoonEvaluatedDay = moon.EvaluatedDay,
                MoonScheduledDay = moon.ScheduledDay,
                MoonLastDay = moon.LastDay,
                MoonCalled = moon.IsCalled,
                NightEvent = (int)moon.Event,
                NightPhase = (int)moon.Phase,
                Weather = (int)input.state.Weather,
                WeatherLeftSeconds = input.state.WeatherSecondsLeft,
            });
        }, ct);
}
