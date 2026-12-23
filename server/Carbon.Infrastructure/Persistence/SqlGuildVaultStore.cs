// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;

namespace Carbon.Infrastructure.Persistence;

/// <summary>
/// Guild vaults over plain ADO.NET (ADR-085; columns of <c>guilds</c>, tables <c>guild_vault_slots</c> and
/// <c>guild_vault_log</c>, migrations <c>0034_guild_vault</c> and <c>0039_gem_sockets</c>). One commit writes the character row, the slots, the level and
/// the log line in one transaction.
/// </summary>
public abstract class SqlGuildVaultStore : IGuildVaultStore
{
    private const string GuildLoadSql = "SELECT vault_level, donated_gold FROM guilds WHERE guild_id = @guild;";

    private const string SlotsLoadSql = """
        SELECT slot, item_id, quantity, instance_id, durability, upgrade_level, freshness_seconds, enchant_lines, enchant_count, sockets
        FROM guild_vault_slots
        WHERE guild_id = @guild
        ORDER BY slot;
        """;

    private const string SlotDeleteSql = "DELETE FROM guild_vault_slots WHERE guild_id = @guild AND slot = @slot;";

    private const string SlotInsertSql = """
        INSERT INTO guild_vault_slots (guild_id, slot, item_id, quantity, instance_id, durability, upgrade_level, freshness_seconds, enchant_lines, enchant_count, sockets)
        VALUES (@guild, @slot, @item, @quantity, @instance, @durability, @upgrade, @freshness, @lines, @count, @sockets);
        """;

    private const string GuildUpdateSql = "UPDATE guilds SET vault_level = @level, donated_gold = @donated WHERE guild_id = @guild;";

    private const string NextSeqSql = "SELECT COALESCE(MAX(seq), 0) + 1 FROM guild_vault_log WHERE guild_id = @guild;";

    private const string LogInsertSql = """
        INSERT INTO guild_vault_log (op_id, guild_id, seq, character_id, character_name, kind, item_id, amount, at_ms)
        VALUES (@op, @guild, @seq, @character, @name, @kind, @item, @amount, @at);
        """;

    // Old lines go, except today's withdrawals: the daily limit counts them.
    private const string LogTrimSql = "DELETE FROM guild_vault_log WHERE guild_id = @guild AND seq <= @last AND NOT (kind = @kind AND at_ms >= @day);";

    private const string LogLoadSql = """
        SELECT character_id, character_name, kind, item_id, amount, at_ms
        FROM guild_vault_log
        WHERE guild_id = @guild
        ORDER BY seq DESC
        LIMIT @limit;
        """;

    private const string WithdrawCountSql =
        "SELECT COUNT(*) FROM guild_vault_log WHERE guild_id = @guild AND character_id = @character AND kind = @kind AND at_ms >= @since;";

    private const string HasItemsSql = "SELECT COUNT(*) FROM guild_vault_slots WHERE guild_id = @guild;";

    private const string CommittedSql = "SELECT COUNT(*) FROM guild_vault_log WHERE op_id = @op;";

    /// <inheritdoc/>
    public async Task<GuildVaultRecord> LoadAsync(Guid guildId, CancellationToken ct = default)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        byte level = 1;
        long donated = 0L;
        DbCommand guild = this.Command(conn, null, GuildLoadSql, ("@guild", this.IdValue(guildId)));
        await using (ConfiguredAsyncDisposable guildScope = guild.ConfigureAwait(false))
        {
            DbDataReader reader = await guild.ExecuteReaderAsync(ct).ConfigureAwait(false);
            await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
            if (await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                level = (byte)Math.Clamp(Number(reader, 0), 1L, byte.MaxValue);
                donated = Number(reader, 1);
            }
        }

        List<GuildVaultSlotRecord> slots = [];
        DbCommand cmd = this.Command(conn, null, SlotsLoadSql, ("@guild", this.IdValue(guildId)));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader slotReader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable slotScope = slotReader.ConfigureAwait(false);
        while (await slotReader.ReadAsync(ct).ConfigureAwait(false))
        {
            ItemSlot item = new(
                (uint)Number(slotReader, 1),
                (int)Number(slotReader, 2),
                unchecked((ulong)Number(slotReader, 3)),
                Convert.ToSingle(slotReader.GetValue(4), CultureInfo.InvariantCulture),
                (byte)Number(slotReader, 5),
                Convert.ToSingle(slotReader.GetValue(6), CultureInfo.InvariantCulture),
                new ItemEnchantments(unchecked((ulong)Number(slotReader, 7)), (byte)Number(slotReader, 8)),
                new ItemSockets((ushort)Number(slotReader, 9)));
            slots.Add(new GuildVaultSlotRecord((byte)Number(slotReader, 0), item));
        }

        return new GuildVaultRecord(level, donated, slots);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<GuildVaultLogEntry>> LoadLogAsync(Guid guildId, int limit, CancellationToken ct = default)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = this.Command(conn, null, LogLoadSql, ("@guild", this.IdValue(guildId)), ("@limit", limit));
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        DbDataReader reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable readerScope = reader.ConfigureAwait(false);
        List<GuildVaultLogEntry> lines = [];
        while (await reader.ReadAsync(ct).ConfigureAwait(false))
        {
            object id = reader.GetValue(0);
            lines.Add(new GuildVaultLogEntry(
                id is Guid g ? g : Guid.Parse((string)id, CultureInfo.InvariantCulture),
                reader.GetString(1),
                (GuildVaultLogKind)Number(reader, 2),
                (ushort)Number(reader, 3),
                Number(reader, 4),
                Number(reader, 5)));
        }

        return lines;
    }

    /// <inheritdoc/>
    public async Task<int> CountWithdrawalsAsync(Guid guildId, Guid characterId, long sinceUnixMs, CancellationToken ct = default) =>
        (int)await this.ScalarAsync(
            WithdrawCountSql,
            ct,
            ("@guild", this.IdValue(guildId)),
            ("@character", this.IdValue(characterId)),
            ("@kind", (int)GuildVaultLogKind.Withdraw),
            ("@since", sinceUnixMs)).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<bool> HasItemsAsync(Guid guildId, CancellationToken ct = default) =>
        await this.ScalarAsync(HasItemsSql, ct, ("@guild", this.IdValue(guildId))).ConfigureAwait(false) > 0L;

    /// <inheritdoc/>
    public async Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default) =>
        await this.ScalarAsync(CommittedSql, ct, ("@op", this.IdValue(operationId))).ConfigureAwait(false) > 0L;

    /// <inheritdoc/>
    public async Task CommitAsync(GuildVaultCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);
        object guild = this.IdValue(commit.GuildId);
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        await this.WriteCharacterAsync(conn, tx, commit.Character, ct).ConfigureAwait(false);
        for (int i = 0; i < commit.Slots.Count; i++)
        {
            (byte slot, ItemSlot item) = commit.Slots[i];
            _ = await this.ExecuteAsync(conn, tx, SlotDeleteSql, ct, ("@guild", guild), ("@slot", (int)slot)).ConfigureAwait(false);
            if (!item.IsEmpty)
            {
                _ = await this.ExecuteAsync(
                    conn,
                    tx,
                    SlotInsertSql,
                    ct,
                    ("@guild", guild),
                    ("@slot", (int)slot),
                    ("@item", (int)item.ItemId),
                    ("@quantity", item.Quantity),
                    ("@instance", unchecked((long)item.InstanceId)),
                    ("@durability", item.Durability),
                    ("@upgrade", (int)item.UpgradeLevel),
                    ("@freshness", item.FreshnessSeconds),
                    ("@lines", unchecked((long)item.Enchantments.PackedLines)),
                    ("@count", (int)item.Enchantments.AppliedCount),
                    ("@sockets", (int)item.Sockets.Packed)).ConfigureAwait(false);
            }
        }

        int updated = await this.ExecuteAsync(conn, tx, GuildUpdateSql, ct, ("@level", (int)commit.Level), ("@donated", commit.Donated), ("@guild", guild))
            .ConfigureAwait(false);
        if (updated != 1)
        {
            throw new InvalidOperationException("The guild of a vault commit is not saved.");
        }

        long seq;
        DbCommand next = this.Command(conn, tx, NextSeqSql, ("@guild", guild));
        await using (ConfiguredAsyncDisposable nextScope = next.ConfigureAwait(false))
        {
            seq = Convert.ToInt64(await next.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
        }

        GuildVaultLogEntry entry = commit.Entry;
        _ = await this.ExecuteAsync(
            conn,
            tx,
            LogInsertSql,
            ct,
            ("@op", this.IdValue(commit.OperationId)),
            ("@guild", guild),
            ("@seq", seq),
            ("@character", this.IdValue(entry.CharacterId)),
            ("@name", entry.CharacterName),
            ("@kind", (int)entry.Kind),
            ("@item", (int)entry.ItemId),
            ("@amount", entry.Amount),
            ("@at", entry.AtUnixMs)).ConfigureAwait(false);
        _ = await this.ExecuteAsync(
            conn,
            tx,
            LogTrimSql,
            ct,
            ("@guild", guild),
            ("@last", seq - SocialLimits.GuildVaultLogLines),
            ("@kind", (int)GuildVaultLogKind.Withdraw),
            ("@day", commit.DayStartUnixMs)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <summary>Opens a connection.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>An open connection the caller disposes.</returns>
    protected abstract Task<DbConnection> OpenAsync(CancellationToken ct);

    /// <summary>Converts an id to the value the provider stores.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The parameter value.</returns>
    protected abstract object IdValue(Guid id);

    /// <summary>Updates the character row inside <paramref name="tx"/>.</summary>
    /// <param name="conn">Open connection.</param>
    /// <param name="tx">The commit's transaction.</param>
    /// <param name="character">The record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the row is written.</returns>
    protected abstract Task WriteCharacterAsync(DbConnection conn, DbTransaction tx, CharacterRecord character, CancellationToken ct);

    private static long Number(DbDataReader reader, int ordinal) => Convert.ToInt64(reader.GetValue(ordinal), CultureInfo.InvariantCulture);

    private DbCommand Command(DbConnection conn, DbTransaction? tx, string sql, params (string Name, object Value)[] parameters)
    {
        DbCommand cmd = conn.CreateCommand();
#pragma warning disable CA2100 // SQL is a compile-time constant; values are parameters.
        cmd.CommandText = sql;
#pragma warning restore CA2100
        cmd.Transaction = tx;
        for (int i = 0; i < parameters.Length; i++)
        {
            DbParameter p = cmd.CreateParameter();
            p.ParameterName = parameters[i].Name;
            p.Value = parameters[i].Value;
            _ = cmd.Parameters.Add(p);
        }

        return cmd;
    }

    private async Task<int> ExecuteAsync(DbConnection conn, DbTransaction tx, string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbCommand cmd = this.Command(conn, tx, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }

    private async Task<long> ScalarAsync(string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        DbConnection conn = await this.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbCommand cmd = this.Command(conn, null, sql, parameters);
        await using ConfiguredAsyncDisposable cmdScope = cmd.ConfigureAwait(false);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false), CultureInfo.InvariantCulture);
    }
}
