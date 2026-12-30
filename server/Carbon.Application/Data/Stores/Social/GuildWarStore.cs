// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Data.Tables.Social;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Social;

/// <summary>Guild war results and renown over <c>Nalix.Database</c> (table <c>guild_war_results</c>, ADR-097 D9).</summary>
public sealed class GuildWarStore
{
    private readonly CarbonDatabase _database;

    internal GuildWarStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads guild war results ended at or after <paramref name="sinceUnixMs"/> ordered by end time.</summary>
    public Task<IReadOnlyList<GuildWarResultRecord>> LoadResultsSinceAsync(long sinceUnixMs, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<GuildWarResultRecord>>(_database.Read(sinceUnixMs, static (snap, since) =>
        {
            List<GuildWarResultRecord> results = [];
            foreach (GuildWarResult row in snap.QueryRange<Guid, GuildWarResult, long>(
                GuildWarResult.IndexByEndedAtMs, since, long.MaxValue))
            {
                results.Add(new GuildWarResultRecord(
                    row.WarId,
                    row.FirstGuildId,
                    row.SecondGuildId,
                    row.EndedAtMs,
                    row.FirstScore,
                    row.SecondScore,
                    row.FirstRenown,
                    row.SecondRenown));
            }

            return results;
        }));
    }

    /// <summary>Inserts a war result and awards renown to both guilds in one transaction.</summary>
    public Task SaveResultAsync(GuildWarResultRecord result, CancellationToken ct = default) =>
        _database.WriteAsync("guild_war_results", "INSERT", result, static (tx, r) =>
        {
            _ = tx.Table<Guid, GuildWarResult>().Insert(new GuildWarResult
            {
                WarId = r.WarId,
                FirstGuildId = r.FirstGuildId,
                SecondGuildId = r.SecondGuildId,
                EndedAtMs = r.EndedUnixMs,
                FirstScore = r.FirstScore,
                SecondScore = r.SecondScore,
                FirstRenown = r.FirstRenown,
                SecondRenown = r.SecondRenown,
            });

            TableSet<Guid, Guild> guilds = tx.Table<Guid, Guild>();
            AddRenown(guilds, r.FirstGuildId, r.FirstRenown);
            AddRenown(guilds, r.SecondGuildId, r.SecondRenown);
        }, ct);

    private static void AddRenown(TableSet<Guid, Guild> guilds, Guid guildId, int delta)
    {
        if (guilds.TryFindByKey(guildId, out Guild guild))
        {
            guild.Renown += delta;
            _ = guilds.Update(in guild);
        }
    }
}
