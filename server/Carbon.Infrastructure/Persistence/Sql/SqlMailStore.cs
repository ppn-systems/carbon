// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Items.Mail;
using Carbon.Infrastructure.Persistence.Caching;

namespace Carbon.Infrastructure.Persistence.Sql;

/// <summary>
/// Mail over plain ADO.NET (ADR-110; tables <c>mails</c>, <c>mail_boxes</c>, <c>mail_send_days</c> and <c>mail_operations</c>). The attached stacks are stored as an inventory blob, so they keep every property. A letter
/// is emptied by one conditional update, so of two racing claims exactly one changes the row.
/// </summary>
public sealed class SqlMailStore : SqlCommitStore, IMailStore
{
    private const long DayMs = 86_400_000L;

    private const string MailColumns =
        "mail_id, sender_id, sender_name, recipient_id, recipient_name, body, gold, items, expires_at_ms, is_read, returned";

    private const string Inbox = " FROM mails WHERE recipient_id = @owner AND expires_at_ms > @now";

    private const string PageSql = "SELECT " + MailColumns + Inbox + " ORDER BY sent_at_ms DESC, mail_id LIMIT @limit OFFSET @offset;";

    private const string FindSql = "SELECT " + MailColumns + Inbox + " AND mail_id = @id;";

    private const string CountSql = "SELECT COUNT(*)" + Inbox + ";";

    private const string UnreadSql = "SELECT COUNT(*)" + Inbox + " AND NOT is_read;";

    private const string RecipientSql = "SELECT id, name FROM characters WHERE LOWER(name) = LOWER(@name) LIMIT 1;";

    private const string ExpiredSql = "SELECT COUNT(*) FROM mails WHERE expires_at_ms <= @now;";

    private const string DropExpiredSql = "DELETE FROM mails WHERE expires_at_ms <= @now AND (returned OR NOT has_contents);";

    // Every right-hand side reads the row as it was, so the two characters change places.
    private const string ReturnExpiredSql =
        "UPDATE mails SET recipient_id = sender_id, recipient_name = sender_name, sender_id = recipient_id, sender_name = recipient_name, " +
        "returned = TRUE, is_read = FALSE, sent_at_ms = @now, expires_at_ms = @expires " +
        "WHERE expires_at_ms <= @now AND NOT returned AND has_contents;";

    private const string DropOperationsSql = "DELETE FROM mail_operations WHERE at_ms <= @before;";

    private const string ReadSql = "UPDATE mails SET is_read = TRUE WHERE mail_id = @id AND recipient_id = @owner;";

    private const string DeleteSql = "DELETE FROM mails WHERE mail_id = @id AND recipient_id = @owner AND NOT has_contents;";

    private const string ExistsSql = "SELECT COUNT(*) FROM mails WHERE mail_id = @id AND recipient_id = @owner;";

    // An update that changes nothing still locks the row until the transaction ends, so concurrent sends to one box wait.
    private const string LockBoxSql =
        "INSERT INTO mail_boxes (owner_id) VALUES (@owner) ON CONFLICT (owner_id) DO UPDATE SET owner_id = excluded.owner_id;";

    private const string InsertSql =
        "INSERT INTO mails (" + MailColumns + ", has_contents, sent_at_ms) VALUES (@id, @sender, @senderName, @owner, @ownerName, " +
        "@body, @gold, @items, @expires, FALSE, FALSE, @contents, @now);";

    private const string ClaimSql =
        "UPDATE mails SET gold = 0, items = @items, has_contents = FALSE, is_read = TRUE " +
        "WHERE mail_id = @id AND recipient_id = @owner AND has_contents AND expires_at_ms > @now;";

    private const string OperationSql = "INSERT INTO mail_operations (operation_id, at_ms) VALUES (@op, @now);";

    private const string CommittedSql = "SELECT COUNT(*) FROM mail_operations WHERE operation_id = @op;";

    private readonly CachedCharacterStore _characters;
    private readonly string _countSendSql;

    /// <summary>Initializes a new instance of the <see cref="SqlMailStore"/> class.</summary>
    /// <param name="database">The database the store runs on.</param>
    /// <param name="characters">The character cache a commit keeps right.</param>
    public SqlMailStore(SqlDatabase database, CachedCharacterStore characters)
        : base(database)
    {
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));

        // One row per sender with the day it counts; the upsert locks it, so concurrent sends count one after the other.
        // A send stamped before midnight and committed after it counts for the new day, never a fresh one.
        _countSendSql =
            "INSERT INTO mail_send_days (sender_id, day, sent) VALUES (@sender, @day, 1) ON CONFLICT (sender_id) DO UPDATE SET " +
            "sent = CASE WHEN excluded.day > mail_send_days.day THEN 1 ELSE mail_send_days.sent + 1 END, " +
            $"day = {database.Larger("mail_send_days.day", "excluded.day")} RETURNING sent;";
    }

    /// <inheritdoc/>
    public async Task ExpireAsync(long nowUnixMs, long keepMs, CancellationToken ct = default)
    {
        // The usual sweep finds nothing: read first, so it takes no write lock.
        if (await this.Database.NumberAsync(ExpiredSql, ct, ("@now", nowUnixMs)).ConfigureAwait(false) == 0L)
        {
            return;
        }

        DbConnection conn = await this.Database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, DropExpiredSql, ct, ("@now", nowUnixMs)).ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, ReturnExpiredSql, ct, ("@now", nowUnixMs), ("@expires", nowUnixMs + keepMs)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task SweepAsync(long finishedBeforeUnixMs, CancellationToken ct = default) =>
        _ = await this.Database.ExecuteAsync(DropOperationsSql, ct, ("@before", finishedBeforeUnixMs)).ConfigureAwait(false);

    /// <inheritdoc/>
    public Task<MailRecipient?> FindRecipientAsync(string name, CancellationToken ct = default) =>
        this.Database.FirstAsync<MailRecipient>(
            RecipientSql, static reader => new MailRecipient(reader.ReadId(0), reader.GetString(1)), ct, ("@name", name));

    /// <inheritdoc/>
    public async Task<MailInbox> ListAsync(Guid characterId, int page, int pageSize, long nowUnixMs, CancellationToken ct = default)
    {
        object owner = this.Database.IdValue(characterId);
        int total = (int)await this.Database.NumberAsync(CountSql, ct, ("@owner", owner), ("@now", nowUnixMs)).ConfigureAwait(false);
        int unread = await this.CountUnreadAsync(characterId, nowUnixMs, ct).ConfigureAwait(false);
        List<MailRecord> rows = await this.MailsAsync(
            PageSql, ct, ("@owner", owner), ("@now", nowUnixMs), ("@limit", pageSize), ("@offset", (long)page * pageSize)).ConfigureAwait(false);
        return new MailInbox(total, unread, rows);
    }

    /// <inheritdoc/>
    public async Task<int> CountUnreadAsync(Guid characterId, long nowUnixMs, CancellationToken ct = default) =>
        (int)await this.Database.NumberAsync(UnreadSql, ct, ("@owner", this.Database.IdValue(characterId)), ("@now", nowUnixMs)).ConfigureAwait(false);

    /// <inheritdoc/>
    public async Task<MailRecord?> FindAsync(Guid characterId, long mailId, long nowUnixMs, CancellationToken ct = default)
    {
        List<MailRecord> rows = await this.MailsAsync(
            FindSql, ct, ("@owner", this.Database.IdValue(characterId)), ("@now", nowUnixMs), ("@id", mailId)).ConfigureAwait(false);
        return rows.Count == 0 ? null : rows[0];
    }

    /// <inheritdoc/>
    public async Task<bool> MarkReadAsync(Guid characterId, long mailId, CancellationToken ct = default) =>
        await this.Database.ExecuteAsync(ReadSql, ct, ("@id", mailId), ("@owner", this.Database.IdValue(characterId))).ConfigureAwait(false) == 1;

    /// <inheritdoc/>
    public async Task<MailResultCode> DeleteAsync(Guid characterId, long mailId, CancellationToken ct = default)
    {
        object owner = this.Database.IdValue(characterId);
        if (await this.Database.ExecuteAsync(DeleteSql, ct, ("@id", mailId), ("@owner", owner)).ConfigureAwait(false) == 1)
        {
            return MailResultCode.Ok;
        }

        return await this.Database.NumberAsync(ExistsSql, ct, ("@id", mailId), ("@owner", owner)).ConfigureAwait(false) == 0L
            ? MailResultCode.MailGone
            : MailResultCode.HasContents;
    }

    /// <inheritdoc/>
    public Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default) =>
        this.IsOperationCommittedAsync(CommittedSql, operationId, ct);

    /// <inheritdoc/>
    public async Task DeliverAsync(MailRecord mail, long nowUnixMs, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(mail);
        DbConnection conn = await this.Database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, LockBoxSql, ct, ("@owner", this.Database.IdValue(mail.RecipientId))).ConfigureAwait(false);
        await this.InsertAsync(conn, tx, mail, nowUnixMs, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public Task<MailResultCode> SendAsync(MailSendCommit send, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(send);
        return this.CommitAsync(send.OperationId, send.Sender, send.NowUnixMs, (conn, tx) => this.PostAsync(conn, tx, send, ct), ct);
    }

    /// <inheritdoc/>
    public Task<MailResultCode> ClaimAsync(MailClaimCommit claim, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(claim);
        return this.CommitAsync(claim.OperationId, claim.Claimer, claim.NowUnixMs, (conn, tx) => this.EmptyAsync(conn, tx, claim, ct), ct);
    }

    // The operation, the letter and the character in one transaction; a write that refuses rolls all of it back.
    private async Task<MailResultCode> CommitAsync(
        Guid operationId, CharacterRecord character, long nowUnixMs, Func<DbConnection, DbTransaction, Task<MailResultCode>> write, CancellationToken ct)
    {
        using CharacterRowCommit row = new(this.Database, _characters, [character]);
        DbConnection conn = await this.Database.OpenAsync(ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable connScope = conn.ConfigureAwait(false);
        DbTransaction tx = await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable txScope = tx.ConfigureAwait(false);

        // Leaving without CommitAsync rolls everything back.
        await this.LockOperationAsync(conn, tx, operationId, ct).ConfigureAwait(false);
        _ = await SqlStatements.ExecuteAsync(conn, tx, OperationSql, ct, ("@op", this.Database.IdValue(operationId)), ("@now", nowUnixMs))
            .ConfigureAwait(false);
        MailResultCode written = await write(conn, tx).ConfigureAwait(false);
        if (written != MailResultCode.Ok)
        {
            return written;
        }

        await row.WriteAsync(conn, tx, ct).ConfigureAwait(false);
        await row.CommitAsync(tx, ct).ConfigureAwait(false);
        return MailResultCode.Ok;
    }

    private async Task<MailResultCode> PostAsync(DbConnection conn, DbTransaction tx, MailSendCommit send, CancellationToken ct)
    {
        if (await SqlStatements.NumberAsync(
            conn, tx, _countSendSql, ct, ("@sender", this.Database.IdValue(send.Sender.Id)), ("@day", send.NowUnixMs / DayMs))
            .ConfigureAwait(false) > send.SendsPerDay)
        {
            return MailResultCode.DailyLimit;
        }

        object owner = this.Database.IdValue(send.Mail.RecipientId);
        _ = await SqlStatements.ExecuteAsync(conn, tx, LockBoxSql, ct, ("@owner", owner)).ConfigureAwait(false);
        if (await SqlStatements.NumberAsync(conn, tx, CountSql, ct, ("@owner", owner), ("@now", send.NowUnixMs)).ConfigureAwait(false) >= send.InboxSize)
        {
            return MailResultCode.InboxFull;
        }

        await this.InsertAsync(conn, tx, send.Mail, send.NowUnixMs, ct).ConfigureAwait(false);
        return MailResultCode.Ok;
    }

    private async Task<MailResultCode> EmptyAsync(DbConnection conn, DbTransaction tx, MailClaimCommit claim, CancellationToken ct) =>
        await SqlStatements.ExecuteAsync(
            conn,
            tx,
            ClaimSql,
            ct,
            ("@items", MailItemsBlob.Pack([])),
            ("@id", claim.MailId),
            ("@owner", this.Database.IdValue(claim.Claimer.Id)),
            ("@now", claim.NowUnixMs)).ConfigureAwait(false) == 1
            ? MailResultCode.Ok
            : MailResultCode.MailGone;

    private async Task InsertAsync(DbConnection conn, DbTransaction tx, MailRecord mail, long nowUnixMs, CancellationToken ct) =>
        _ = await SqlStatements.ExecuteAsync(
            conn,
            tx,
            InsertSql,
            ct,
            ("@id", mail.MailId),
            ("@sender", this.Database.IdValue(mail.SenderId)),
            ("@senderName", mail.SenderName),
            ("@owner", this.Database.IdValue(mail.RecipientId)),
            ("@ownerName", mail.RecipientName),
            ("@body", mail.Text),
            ("@gold", mail.Gold),
            ("@items", MailItemsBlob.Pack(mail.Items)),
            ("@expires", mail.ExpiresAtUnixMs),
            ("@contents", mail.HasContents),
            ("@now", nowUnixMs)).ConfigureAwait(false);

    private static MailRecord ReadMail(DbDataReader reader)
    {
        long id = reader.Number(0);
        return new MailRecord(
            id,
            reader.ReadId(1),
            reader.GetString(2),
            reader.ReadId(3),
            reader.GetString(4),
            reader.GetString(5),
            reader.Number(6),
            MailItemsBlob.Unpack((byte[])reader.GetValue(7), id),
            reader.Number(8),
            reader.GetBoolean(9),
            reader.GetBoolean(10));
    }

    private Task<List<MailRecord>> MailsAsync(string sql, CancellationToken ct, params (string Name, object Value)[] parameters) =>
        this.Database.RowsAsync(sql, ReadMail, ct, parameters);
}
