// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Maps.Environment;
using Carbon.Maps.Days;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>The kept clocks in SQL (table <c>world_clocks</c>, ADR-200).</summary>
public sealed class SqlWorldClockStore : IWorldClockStore
{
    private const string LoadSql = """
        SELECT time_ms, frozen, frozen_hour, moon_evaluated_day, moon_scheduled_day, moon_last_day, moon_called,
               night_event, night_phase, weather, weather_left_seconds
        FROM world_clocks WHERE world_id = @world;
        """;

    private const string UpsertSql = """
        INSERT INTO world_clocks (world_id, time_ms, frozen, frozen_hour, moon_evaluated_day, moon_scheduled_day,
            moon_last_day, moon_called, night_event, night_phase, weather, weather_left_seconds)
        VALUES (@world, @time, @frozen, @hour, @evaluated, @scheduled, @last, @called, @event, @phase, @weather, @left)
        ON CONFLICT (world_id) DO UPDATE
        SET time_ms = excluded.time_ms,
            frozen = excluded.frozen,
            frozen_hour = excluded.frozen_hour,
            moon_evaluated_day = excluded.moon_evaluated_day,
            moon_scheduled_day = excluded.moon_scheduled_day,
            moon_last_day = excluded.moon_last_day,
            moon_called = excluded.moon_called,
            night_event = excluded.night_event,
            night_phase = excluded.night_phase,
            weather = excluded.weather,
            weather_left_seconds = excluded.weather_left_seconds;
        """;

    private readonly SqlDatabase _database;

    /// <summary>Initializes a new instance of the <see cref="SqlWorldClockStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    public SqlWorldClockStore(SqlDatabase database) => _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <inheritdoc/>
    public async Task<WorldClockState?> LoadAsync(string worldId, CancellationToken ct = default) =>
        await _database.FirstAsync<WorldClockState?>(LoadSql, static reader => Read(reader), ct, ("@world", worldId)).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task SaveAsync(string worldId, WorldClockState state, CancellationToken ct = default)
    {
        BloodMoonMemory moon = state.BloodMoon;
        _ = await _database.ExecuteAsync(
            UpsertSql,
            ct,
            ("@world", worldId),
            ("@time", state.TimeMilliseconds),
            ("@frozen", state.IsTimeFrozen),
            ("@hour", state.FrozenHour),
            ("@evaluated", moon.EvaluatedDay),
            ("@scheduled", moon.ScheduledDay),
            ("@last", moon.LastDay),
            ("@called", moon.IsCalled),
            ("@event", (int)moon.Event),
            ("@phase", (int)moon.Phase),
            ("@weather", (int)state.Weather),
            ("@left", state.WeatherSecondsLeft)).ConfigureAwait(false);
    }

    private static WorldClockState Read(DbDataReader reader) =>
        new(
            reader.GetInt64(0),
            reader.GetBoolean(1),
            reader.GetFloat(2),
            new BloodMoonMemory(
                reader.GetInt32(3),
                reader.GetInt32(4),
                reader.GetInt32(5),
                reader.GetBoolean(6),
                (NightEventKind)reader.GetInt32(7),
                (NightEventPhase)reader.GetInt32(8)),
            (WeatherKind)reader.GetInt32(9),
            reader.GetInt32(10));
}
