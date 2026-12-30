// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Data.Tables.Identity;
using Carbon.Application.Data.Tables.Social;
using Carbon.Contracts.Social.Guilds;
using Nalix.Database;
using GuildMemberTable = Carbon.Application.Data.Tables.Social.GuildMember;
using GuildTable = Carbon.Application.Data.Tables.Social.Guild;

namespace Carbon.Application.Data.Stores.Social;

/// <summary>Guilds and their members over <c>Nalix.Database</c> (tables <c>guilds</c>, <c>guild_members</c>, ADR-060).</summary>
public sealed class GuildStore
{
    private readonly CarbonDatabase _database;

    internal GuildStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads all guilds with their members joined against current character standing.</summary>
    public Task<IReadOnlyList<GuildRecord>> LoadGuildsAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<GuildRecord>>(_database.Read(static snap =>
        {
            Dictionary<Guid, List<Carbon.Social.Guilds.GuildMember>> membersByGuild = [];
            foreach (GuildMemberTable m in snap.Scan<Guid, GuildMemberTable>())
            {
                if (!membersByGuild.TryGetValue(m.GuildId, out List<Carbon.Social.Guilds.GuildMember>? list))
                {
                    list = [];
                    membersByGuild[m.GuildId] = list;
                }

                (ulong power, byte classId, long lastOnlineSec) = snap.TryFindByKey<Guid, Character>(m.CharacterId, out Character ch)
                    ? (ch.Power, ch.ClassId, ch.LastOnlineMs / 1000L)
                    : (0UL, (byte)0, 0L);
                list.Add(new Carbon.Social.Guilds.GuildMember(
                    m.CharacterId, m.CharacterName, (GuildRank)m.Rank, power, classId, lastOnlineSec, m.JoinedAtMs / 1000L));
            }

            List<GuildRecord> guilds = [];
            foreach (GuildTable g in snap.Scan<Guid, GuildTable>())
            {
                List<Carbon.Social.Guilds.GuildMember> members =
                    membersByGuild.TryGetValue(g.GuildId, out List<Carbon.Social.Guilds.GuildMember>? list) ? list : [];
                if (members.Count > 1)
                {
                    members.Sort(static (a, b) =>
                    {
                        long aj = a.JoinedUnixSeconds <= 0 ? long.MaxValue : a.JoinedUnixSeconds;
                        long bj = b.JoinedUnixSeconds <= 0 ? long.MaxValue : b.JoinedUnixSeconds;
                        int cmp = aj.CompareTo(bj);
                        return cmp != 0 ? cmp : a.CharacterId.CompareTo(b.CharacterId);
                    });
                }

                guilds.Add(new GuildRecord(
                    g.GuildId,
                    g.Name,
                    g.Tag,
                    DateTimeOffset.FromUnixTimeMilliseconds(g.CreatedAtMs),
                    members,
                    g.Notice,
                    g.Renown));
            }

            return guilds;
        }));
    }

    internal Action<GuildRecord>? OnSaveGuild { get; set; }

    internal Action<Guid>? OnDeleteGuild { get; set; }

    /// <summary>Upserts a guild and replaces its member list in one transaction.</summary>
    public Task SaveGuildAsync(GuildRecord guild, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(guild);
        this.OnSaveGuild?.Invoke(guild);
        return _database.WriteAsync("guilds", "UPSERT", (db: _database, guild), static (tx, state) =>
        {
            GuildRecord g = state.guild;
            if (g.Members.Count > 0)
            {
                state.db.ThrowIfTableBlocked("guild_members", "INSERT");
            }

            TableSet<Guid, GuildTable> guilds = tx.Table<Guid, GuildTable>();
            if (guilds.TryFindByKey(g.GuildId, out GuildTable existing))
            {
                existing.Name = g.Name;
                existing.NameKey = g.Name.ToLowerInvariant();
                existing.Tag = g.Tag;
                existing.Notice = g.Notice ?? string.Empty;
                _ = guilds.Update(in existing);
            }
            else
            {
                _ = guilds.Insert(new GuildTable
                {
                    GuildId = g.GuildId,
                    Name = g.Name,
                    NameKey = g.Name.ToLowerInvariant(),
                    Tag = g.Tag,
                    CreatedAtMs = g.CreatedUtc.ToUnixTimeMilliseconds(),
                    Notice = g.Notice ?? string.Empty,
                    VaultLevel = 1,
                    DonatedGold = 0L,
                    Renown = g.Renown,
                    LastVaultLogSeq = 0L,
                });
            }

            TableSet<Guid, GuildMemberTable> members = tx.Table<Guid, GuildMemberTable>();
            _ = members.ExecuteDeleteByIndex(GuildMemberTable.IndexByGuildId, g.GuildId);
            for (int i = 0; i < g.Members.Count; i++)
            {
                Carbon.Social.Guilds.GuildMember m = g.Members[i];
                members.Upsert(new GuildMemberTable
                {
                    CharacterId = m.CharacterId,
                    GuildId = g.GuildId,
                    CharacterName = m.Name,
                    Rank = (int)m.Rank,
                    JoinedAtMs = m.JoinedUnixSeconds * 1000L,
                });
            }
        }, ct);
    }

    /// <summary>Deletes a guild along with its members, applications, vault slots, and vault log.</summary>
    public Task DeleteGuildAsync(Guid guildId, CancellationToken ct = default)
    {
        this.OnDeleteGuild?.Invoke(guildId);
        return _database.WriteAsync("guilds", "DELETE", guildId, static (tx, id) =>
        {
            _ = tx.Table<Guid, GuildMemberTable>().ExecuteDeleteByIndex(GuildMemberTable.IndexByGuildId, id);
            _ = tx.Table<ulong, GuildApplication>().ExecuteDeleteByIndex(GuildApplication.IndexByGuildId, id);
            _ = tx.Table<ulong, GuildVaultSlot>().ExecuteDeleteByIndex(GuildVaultSlot.IndexByGuildId, id);
            _ = tx.Table<ulong, GuildVaultLog>().ExecuteDeleteByIndex(GuildVaultLog.IndexByGuildId, id);
            _ = tx.Table<Guid, GuildTable>().Delete(id);
        }, ct);
    }
}
