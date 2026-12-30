// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Data.Tables.Social;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Social;

/// <summary>Guild vaults over <c>Nalix.Database</c> (tables <c>guilds</c>, <c>guild_vault_slots</c>, <c>guild_vault_log</c>, ADR-085).</summary>
public sealed class GuildVaultStore
{
    private readonly CarbonDatabase _database;

    internal GuildVaultStore(CarbonDatabase database) => _database = database;

    /// <summary>Loads vault metadata and occupied slots for <paramref name="guildId"/>.</summary>
    public Task<GuildVaultRecord> LoadAsync(Guid guildId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_database.Read(guildId, static (snap, id) =>
        {
            byte level = 1;
            long donated = 0L;
            if (snap.TryFindByKey<Guid, Guild>(id, out Guild g))
            {
                level = Math.Max((byte)1, g.VaultLevel);
                donated = g.DonatedGold;
            }

            List<GuildVaultSlotRecord> slots = [];
            foreach (GuildVaultSlot s in snap.QueryIndex<ulong, GuildVaultSlot, Guid>(GuildVaultSlot.IndexByGuildId, id))
            {
                slots.Add(new GuildVaultSlotRecord(s.Slot, ToItemSlot(in s)));
            }

            slots.Sort(static (a, b) => a.Slot.CompareTo(b.Slot));
            return new GuildVaultRecord(level, donated, slots);
        }));
    }

    /// <summary>Loads the newest <paramref name="limit"/> vault log entries for <paramref name="guildId"/>.</summary>
    public Task<IReadOnlyList<GuildVaultLogEntry>> LoadLogAsync(Guid guildId, int limit, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        _database.BeforeTaggedReadHook?.Invoke("guild_vault_log", "log");
        return Task.FromResult<IReadOnlyList<GuildVaultLogEntry>>(_database.Read((guildId, limit), static (snap, state) =>
        {
            List<GuildVaultLog> rows = [];
            foreach (GuildVaultLog row in snap.QueryRange<ulong, GuildVaultLog, (Guid, long)>(
                GuildVaultLog.IndexByGuildIdAndSeq, (state.guildId, long.MinValue), (state.guildId, long.MaxValue)))
            {
                rows.Add(row);
            }

            List<GuildVaultLogEntry> result = new(Math.Min(rows.Count, Math.Max(0, state.limit)));
            for (int i = rows.Count - 1; i >= 0 && result.Count < state.limit; i--)
            {
                GuildVaultLog r = rows[i];
                result.Add(new GuildVaultLogEntry(
                    r.CharacterId, r.CharacterName, (GuildVaultLogKind)r.Kind, r.ItemId, r.Amount, r.AtMs));
            }

            return result;
        }));
    }

    /// <summary>Counts withdrawals by <paramref name="characterId"/> since <paramref name="sinceUnixMs"/>.</summary>
    public Task<int> CountWithdrawalsAsync(Guid guildId, Guid characterId, long sinceUnixMs, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (_database.BeforeTaggedReadHook is { } hook)
        {
            hook("guild_vault_log", characterId.ToString("N"));
        }

        return Task.FromResult(_database.Read((guildId, characterId, sinceUnixMs), static (snap, state) =>
        {
            int count = 0;
            foreach (GuildVaultLog r in snap.QueryIndex<ulong, GuildVaultLog, Guid>(GuildVaultLog.IndexByGuildId, state.guildId))
            {
                if (r.CharacterId == state.characterId &&
                    r.Kind == (int)GuildVaultLogKind.Withdraw &&
                    r.AtMs >= state.sinceUnixMs)
                {
                    count++;
                }
            }

            return count;
        }));
    }

    /// <summary>Returns whether any item slot is occupied in <paramref name="guildId"/>'s vault.</summary>
    public Task<bool> HasItemsAsync(Guid guildId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_database.Read(guildId, static (snap, id) =>
        {
            foreach (GuildVaultSlot _ in snap.QueryIndex<ulong, GuildVaultSlot, Guid>(GuildVaultSlot.IndexByGuildId, id))
            {
                return true;
            }

            return false;
        }));
    }

    /// <summary>Commits character changes, slot updates, guild level/donation, and vault log atomically.</summary>
    public Task CommitAsync(GuildVaultCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);

        return _database.WriteAsync("guild_vault_log", "COMMIT", (db: _database, commit), static (tx, state) =>
        {
            GuildVaultCommit c = state.commit;
            state.db.ThrowIfTableBlocked("characters", "UPDATE");
            for (int i = 0; i < c.Slots.Count; i++)
            {
                state.db.ThrowIfTableBlocked("guild_vault_slots", c.Slots[i].Item.IsEmpty ? "DELETE" : "INSERT");
            }

            state.db.ThrowIfTableBlocked("guilds", "UPDATE");
            state.db.ThrowIfTableBlocked("guild_vault_log", "INSERT");
            state.db.ThrowIfTableBlocked("guild_vault_log", "DELETE");

            TableSet<Guid, Guild> guilds = tx.Table<Guid, Guild>();
            if (!guilds.TryFindByKey(c.GuildId, out Guild guild))
            {
                throw new InvalidOperationException("The guild of a vault commit is not saved.");
            }

            CharacterStore.WriteBatch(tx, [c.Character], ignoreMissing: false);

            TableSet<ulong, GuildVaultSlot> slots = tx.Table<ulong, GuildVaultSlot>();
            for (int i = 0; i < c.Slots.Count; i++)
            {
                (byte slot, ItemSlot item) = c.Slots[i];
                bool exists = slots.TryFindByUniqueIndex(
                    GuildVaultSlot.IndexByGuildIdAndSlot, (c.GuildId, slot), out GuildVaultSlot existing);

                if (item.IsEmpty)
                {
                    if (exists)
                    {
                        _ = slots.Delete(existing.Id);
                    }

                    continue;
                }

                GuildVaultSlot updated = new()
                {
                    Id = exists ? existing.Id : 0UL,
                    GuildId = c.GuildId,
                    Slot = slot,
                    ItemId = item.ItemId,
                    Quantity = item.Quantity,
                    InstanceId = item.InstanceId,
                    Durability = item.Durability,
                    UpgradeLevel = item.UpgradeLevel,
                    FreshnessSeconds = item.FreshnessSeconds,
                    EnchantLines = item.Enchantments.PackedLines,
                    EnchantCount = item.Enchantments.AppliedCount,
                    Sockets = item.Sockets.Packed,
                };

                if (exists)
                {
                    _ = slots.Update(in updated);
                }
                else
                {
                    _ = slots.Insert(updated);
                }
            }

            long seq = guild.LastVaultLogSeq + 1L;
            guild.VaultLevel = c.Level;
            guild.DonatedGold = c.Donated;
            guild.LastVaultLogSeq = seq;
            _ = guilds.Update(in guild);

            TableSet<ulong, GuildVaultLog> logs = tx.Table<ulong, GuildVaultLog>();
            GuildVaultLogEntry entry = c.Entry;
            _ = logs.Insert(new GuildVaultLog
            {
                GuildId = c.GuildId,
                Seq = seq,
                CharacterId = entry.CharacterId,
                CharacterName = entry.CharacterName,
                Kind = (int)entry.Kind,
                ItemId = entry.ItemId,
                Amount = entry.Amount,
                AtMs = entry.AtUnixMs,
            });

            long cutoffSeq = seq - SocialLimits.GuildVaultLogLines;
            if (cutoffSeq > 0L)
            {
                List<ulong> pruneIds = [];
                foreach (GuildVaultLog log in logs.QueryRange(
                    GuildVaultLog.IndexByGuildIdAndSeq, (c.GuildId, long.MinValue), (c.GuildId, cutoffSeq)))
                {
                    if (!(log.Kind == (int)GuildVaultLogKind.Withdraw && log.AtMs >= c.DayStartUnixMs))
                    {
                        pruneIds.Add(log.Id);
                    }
                }

                for (int i = 0; i < pruneIds.Count; i++)
                {
                    _ = logs.Delete(pruneIds[i]);
                }
            }
        }, ct);
    }

    private static ItemSlot ToItemSlot(in GuildVaultSlot row) => new(
        row.ItemId,
        row.Quantity,
        row.InstanceId,
        row.Durability,
        row.UpgradeLevel,
        row.FreshnessSeconds,
        new ItemEnchantments(row.EnchantLines, row.EnchantCount),
        new ItemSockets(row.Sockets));
}
