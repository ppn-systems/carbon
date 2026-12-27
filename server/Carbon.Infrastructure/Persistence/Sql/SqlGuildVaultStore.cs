// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Items.Containers;
using Carbon.Infrastructure.Persistence.Caching;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>
/// Guild vaults over plain ADO.NET (ADR-085; columns of <c>guilds</c>, tables <c>guild_vault_slots</c> and
/// <c>guild_vault_log</c>). One commit writes the character row, the slots, the level and
/// the log line in one transaction.
/// </summary>
public sealed class SqlGuildVaultStore : SqlCommitStore, IGuildVaultStore
{
    /// <summary>Deletes every slot of one guild's vault (<c>@id</c>); the end of a guild runs it in its own transaction.</summary>
    internal const string DeleteSlotsOfGuildSql = "DELETE FROM guild_vault_slots WHERE guild_id = @id;";

    /// <summary>Deletes one guild's vault log (<c>@id</c>); the end of a guild runs it in its own transaction.</summary>
    internal const string DeleteLogOfGuildSql = "DELETE FROM guild_vault_log WHERE guild_id = @id;";

    private const string GuildLoadSql = "SELECT vault_level, donated_gold FROM guilds WHERE guild_id = @guild;";

    private const string SlotsLoadSql =
        "SELECT slot, " + ItemColumns.List + " FROM guild_vault_slots WHERE guild_id = @guild ORDER BY slot;";

    private const string SlotDeleteSql = "DELETE FROM guild_vault_slots WHERE guild_id = @guild AND slot = @slot;";

    private const string SlotInsertSql =
        "INSERT INTO guild_vault_slots (guild_id, slot, " + ItemColumns.List + ") VALUES (@guild, @slot, " + ItemColumns.Values + ");";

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

    private readonly CachedCharacterStore _characters;

    /// <summary>Initializes a new instance of the <see cref="SqlGuildVaultStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    /// <param name="characters">The character cache a commit keeps right.</param>
    public SqlGuildVaultStore(SqlDatabase database, CachedCharacterStore characters)
        : base(database) => _characters = characters ?? throw new ArgumentNullException(nameof(characters));

    /// <inheritdoc/>
    public async Task<GuildVaultRecord> LoadAsync(Guid guildId, CancellationToken ct = default)
    {
        DbConnection conn = await this.Database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        object guild = this.Database.IdValue(guildId);
        (byte Level, long Donated)? saved = await SqlStatements.FirstAsync<(byte, long)?>(
            conn,
            null,
            GuildLoadSql,
            static reader => ((byte)Math.Clamp(reader.Number(0), 1L, byte.MaxValue), reader.Number(1)),
            ct,
            ("@guild", guild)).ConfigureAwait(false);
        List<GuildVaultSlotRecord> slots = await SqlStatements.RowsAsync(
            conn,
            null,
            SlotsLoadSql,
            static reader => new GuildVaultSlotRecord((byte)reader.Number(0), ItemColumns.Read(reader, 1)),
            ct,
            ("@guild", guild)).ConfigureAwait(false);
        return new GuildVaultRecord(saved?.Level ?? 1, saved?.Donated ?? 0L, slots);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<GuildVaultLogEntry>> LoadLogAsync(Guid guildId, int limit, CancellationToken ct = default) =>
        await this.Database.RowsAsync(LogLoadSql, ReadLine, ct, ("@guild", this.Database.IdValue(guildId)), ("@limit", limit)).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<int> CountWithdrawalsAsync(Guid guildId, Guid characterId, long sinceUnixMs, CancellationToken ct = default) =>
        (int)await this.Database.NumberAsync(
            WithdrawCountSql,
            ct,
            ("@guild", this.Database.IdValue(guildId)),
            ("@character", this.Database.IdValue(characterId)),
            ("@kind", (int)GuildVaultLogKind.Withdraw),
            ("@since", sinceUnixMs)).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<bool> HasItemsAsync(Guid guildId, CancellationToken ct = default) =>
        await this.Database.NumberAsync(HasItemsSql, ct, ("@guild", this.Database.IdValue(guildId))).ConfigureAwait(false) > 0L;

    /// <inheritdoc/>
    public Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default) =>
        this.IsOperationCommittedAsync(CommittedSql, operationId, ct);

    /// <inheritdoc/>
    public async Task CommitAsync(GuildVaultCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);
        object guild = this.Database.IdValue(commit.GuildId);
        using CharacterRowCommit row = new(this.Database, _characters, [commit.Character]);
        DbConnection conn = await this.Database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        await this.LockOperationAsync(conn, tx, commit.OperationId, ct).ConfigureAwait(false);
        await row.WriteAsync(conn, tx, ct).ConfigureAwait(false);
        await this.WriteSlotsAsync(conn, tx, guild, commit.Slots, ct).ConfigureAwait(false);
        int updated = await SqlStatements.ExecuteAsync(conn, tx, GuildUpdateSql, ct, ("@level", (int)commit.Level), ("@donated", commit.Donated), ("@guild", guild))
            .ConfigureAwait(false);
        if (updated != 1)
        {
            throw new InvalidOperationException("The guild of a vault commit is not saved.");
        }

        long seq = await SqlStatements.NumberAsync(conn, tx, NextSeqSql, ct, ("@guild", guild)).ConfigureAwait(false);
        GuildVaultLogEntry entry = commit.Entry;
        _ = await SqlStatements.ExecuteAsync(
            conn,
            tx,
            LogInsertSql,
            ct,
            ("@op", this.Database.IdValue(commit.OperationId)),
            ("@guild", guild),
            ("@seq", seq),
            ("@character", this.Database.IdValue(entry.CharacterId)),
            ("@name", entry.CharacterName),
            ("@kind", (int)entry.Kind),
            ("@item", (int)entry.ItemId),
            ("@amount", entry.Amount),
            ("@at", entry.AtUnixMs)).ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(
            conn,
            tx,
            LogTrimSql,
            ct,
            ("@guild", guild),
            ("@last", seq - SocialLimits.GuildVaultLogLines),
            ("@kind", (int)GuildVaultLogKind.Withdraw),
            ("@day", commit.DayStartUnixMs)).ConfigureAwait(false);
        await row.CommitAsync(tx, ct).ConfigureAwait(false);
    }

    private static GuildVaultLogEntry ReadLine(DbDataReader reader) => new(
        reader.ReadId(0),
        reader.GetString(1),
        (GuildVaultLogKind)reader.Number(2),
        (ushort)reader.Number(3),
        reader.Number(4),
        reader.Number(5));

    // The changed slots are different ones, so all are cleared before any is filled.
    private async Task WriteSlotsAsync(DbConnection conn, DbTransaction tx, object guild, IReadOnlyList<GuildVaultSlotRecord> slots, CancellationToken ct)
    {
        List<(string Name, object Value)[]> cleared = new(slots.Count);
        List<(string Name, object Value)[]> filled = new(slots.Count);
        for (int i = 0; i < slots.Count; i++)
        {
            (byte slot, ItemSlot item) = slots[i];
            cleared.Add([("@guild", guild), ("@slot", (int)slot)]);
            if (!item.IsEmpty)
            {
                filled.Add([("@guild", guild), ("@slot", (int)slot), .. ItemColumns.Parameters(item)]);
            }
        }

        _ = await this.Database.ExecuteRowsAsync(conn, tx, SlotDeleteSql, cleared, ct).ConfigureAwait(false);
        _ = await this.Database.ExecuteRowsAsync(conn, tx, SlotInsertSql, filled, ct).ConfigureAwait(false);
    }
}
