// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Data.Tables.Identity;
using Carbon.Application.Data.Tables.Social;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Social;

/// <summary>Pending guild applications over <c>Nalix.Database</c> (table <c>guild_applications</c>, ADR-066).</summary>
public sealed class GuildApplicationStore
{
    private readonly CarbonDatabase _database;

    internal GuildApplicationStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads all pending guild applications joined with character power and class.</summary>
    public Task<IReadOnlyList<GuildApplicationRecord>> LoadGuildApplicationsAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<GuildApplicationRecord>>(_database.Read(static snap =>
        {
            List<GuildApplicationRecord> list = [];
            foreach (GuildApplication row in snap.Scan<ulong, GuildApplication>())
            {
                (ulong power, byte classId) = snap.TryFindByKey<Guid, Character>(row.CharacterId, out Character ch)
                    ? (ch.Power, ch.ClassId)
                    : (0UL, (byte)0);
                list.Add(new GuildApplicationRecord(
                    row.GuildId,
                    row.CharacterId,
                    row.CharacterName,
                    DateTimeOffset.FromUnixTimeMilliseconds(row.CreatedAtMs),
                    power,
                    classId));
            }

            return list;
        }));
    }

    internal Action<GuildApplicationRecord>? OnUpsertApplication { get; set; }

    internal Action<Guid, Guid>? OnDeleteApplication { get; set; }

    internal Action<Guid>? OnDeleteApplicationsForCharacter { get; set; }

    /// <summary>Upserts a guild application.</summary>
    public Task UpsertGuildApplicationAsync(GuildApplicationRecord application, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(application);
        this.OnUpsertApplication?.Invoke(application);
        return _database.WriteAsync("guild_applications", "UPSERT", application, static (tx, app) =>
        {
            TableSet<ulong, GuildApplication> table = tx.Table<ulong, GuildApplication>();
            if (table.TryFindByUniqueIndex(
                GuildApplication.IndexByGuildIdAndCharacterId, (app.GuildId, app.CharacterId), out GuildApplication existing))
            {
                existing.CharacterName = app.CharacterName;
                existing.CreatedAtMs = app.CreatedUtc.ToUnixTimeMilliseconds();
                _ = table.Update(in existing);
            }
            else
            {
                _ = table.Insert(new GuildApplication
                {
                    GuildId = app.GuildId,
                    CharacterId = app.CharacterId,
                    CharacterName = app.CharacterName,
                    CreatedAtMs = app.CreatedUtc.ToUnixTimeMilliseconds(),
                });
            }
        }, ct);
    }

    /// <summary>Deletes one guild application.</summary>
    public Task DeleteGuildApplicationAsync(Guid guildId, Guid characterId, CancellationToken ct = default)
    {
        this.OnDeleteApplication?.Invoke(guildId, characterId);
        return _database.WriteAsync("guild_applications", "DELETE", (guildId, characterId), static (tx, pair) =>
        {
            TableSet<ulong, GuildApplication> table = tx.Table<ulong, GuildApplication>();
            if (table.TryFindByUniqueIndex(
                GuildApplication.IndexByGuildIdAndCharacterId, (pair.guildId, pair.characterId), out GuildApplication existing))
            {
                _ = table.Delete(existing.Id);
            }
        }, ct);
    }

    /// <summary>Deletes all guild applications submitted by <paramref name="characterId"/>.</summary>
    public Task DeleteGuildApplicationsForCharacterAsync(Guid characterId, CancellationToken ct = default)
    {
        this.OnDeleteApplicationsForCharacter?.Invoke(characterId);
        return _database.WriteAsync("guild_applications", "DELETE", characterId, static (tx, id) =>
        {
            _ = tx.Table<ulong, GuildApplication>().ExecuteDeleteByIndex(GuildApplication.IndexByCharacterId, id);
        }, ct);
    }
}
