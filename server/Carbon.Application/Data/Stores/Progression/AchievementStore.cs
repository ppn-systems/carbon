// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Data.Tables.Progression;

namespace Carbon.Application.Data.Stores.Progression;

/// <summary>Achievement progress over <c>Nalix.Database</c> (table <c>character_achievements</c>, ADR-108 D7).</summary>
public sealed class AchievementStore
{
    private readonly CarbonDatabase _database;

    internal AchievementStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads achievement progress for <paramref name="characterId"/>.</summary>
    public Task<CharacterAchievementRecord?> LoadAsync(Guid characterId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return _database.ReadAsync(characterId, static (snap, id) =>
            snap.TryFindByKey<Guid, CharacterAchievement>(id, out CharacterAchievement row)
                ? new CharacterAchievementRecord(id, row.Counters, row.Earned, row.TitleId)
                : null, ct);
    }

    /// <summary>Upserts achievement progress for a character.</summary>
    public Task UpsertAsync(CharacterAchievementRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        return _database.WriteAsync("character_achievements", "UPSERT", record, static (tx, r) =>
        {
            tx.Table<Guid, CharacterAchievement>().Upsert(new CharacterAchievement
            {
                CharacterId = r.CharacterId,
                Counters = r.Counters,
                Earned = r.Earned,
                TitleId = r.TitleId,
            });
        }, ct);
    }
}
