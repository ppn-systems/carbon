// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Application.Data.Stores.Identity;
using Carbon.Application.Data.Tables.Economy;
using Carbon.Application.Data.Tables.Identity;
using Carbon.Contracts.Items.Mail;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Nalix.Database;

namespace Carbon.Application.Data.Stores.Economy;

/// <summary>Player mail over <c>Nalix.Database</c> (tables <c>mails</c>, <c>mail_send_days</c>, ADR-110).</summary>
public sealed class MailStore
{
    private const long DayMs = 86_400_000L;

    private readonly CarbonDatabase _database;

    internal MailStore(CarbonDatabase database) => _database = database;

    /// <summary>Expires mail at or before <paramref name="nowUnixMs"/>, deleting empty/returned mail and returning unclaimed attachments.</summary>
    public Task ExpireAsync(long nowUnixMs, long keepMs, CancellationToken ct = default)
    {
        bool hasExpired = _database.Read(nowUnixMs, static (snap, now) =>
        {
            foreach (MailMessage _ in snap.QueryRange<long, MailMessage, long>(MailMessage.IndexByExpiresAtMs, long.MinValue, now))
            {
                return true;
            }

            return false;
        });

        if (!hasExpired)
        {
            return Task.CompletedTask;
        }

        return _database.WriteAsync("mails", "UPDATE", (nowUnixMs, keepMs), static (tx, state) =>
        {
            TableSet<long, MailMessage> table = tx.Table<long, MailMessage>();
            List<MailMessage> expired = [];
            foreach (MailMessage row in table.QueryRange(MailMessage.IndexByExpiresAtMs, long.MinValue, state.nowUnixMs))
            {
                expired.Add(row);
            }

            for (int i = 0; i < expired.Count; i++)
            {
                MailMessage row = expired[i];
                if (row.Returned || !row.HasContents)
                {
                    _ = table.Delete(row.MailId);
                    continue;
                }

                Guid origSenderId = row.SenderId;
                string origSenderName = row.SenderName;
                row.SenderId = row.RecipientId;
                row.SenderName = row.RecipientName;
                row.RecipientId = origSenderId;
                row.RecipientName = origSenderName;
                row.Returned = true;
                row.IsRead = false;
                row.SentAtMs = state.nowUnixMs;
                row.NegatedSentAtMs = unchecked(-state.nowUnixMs);
                row.ExpiresAtMs = state.nowUnixMs + state.keepMs;
                _ = table.Update(in row);
            }
        }, ct);
    }

    /// <summary>Finds a recipient character by case-insensitive name.</summary>
    public Task<MailRecipient?> FindRecipientAsync(string name, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(name))
        {
            return Task.FromResult<MailRecipient?>(null);
        }

        string normalized = name.ToLowerInvariant();
        return Task.FromResult(_database.Read(normalized, static (snap, norm) =>
            snap.TryFindByUniqueIndex(Character.IndexByNormalizedName, norm, out Character row)
                ? new MailRecipient(row.Id, row.Name)
                : null));
    }

    /// <summary>Lists one page of non-expired inbox mail for <paramref name="characterId"/>.</summary>
    public Task<MailInbox> ListAsync(Guid characterId, int page, int pageSize, long nowUnixMs, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_database.Read((characterId, page, pageSize, nowUnixMs), static (snap, state) =>
        {
            int skip = state.page * state.pageSize;
            int total = 0;
            int unread = 0;
            List<MailRecord> rows = new(state.pageSize);

            foreach (MailMessage row in snap.QueryRange<long, MailMessage, (Guid, long, long)>(
                MailMessage.IndexByRecipientIdAndNegatedSentAtMsAndMailId,
                (state.characterId, long.MinValue, long.MinValue),
                (state.characterId, long.MaxValue, long.MaxValue)))
            {
                if (row.ExpiresAtMs <= state.nowUnixMs)
                {
                    continue;
                }

                if (!row.IsRead)
                {
                    unread++;
                }

                if (total >= skip && rows.Count < state.pageSize)
                {
                    rows.Add(ToRecord(in row));
                }

                total++;
            }

            return new MailInbox(total, unread, rows);
        }));
    }

    /// <summary>Counts unread non-expired inbox mail for <paramref name="characterId"/>.</summary>
    public Task<int> CountUnreadAsync(Guid characterId, long nowUnixMs, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_database.Read((characterId, nowUnixMs), static (snap, state) =>
        {
            int unread = 0;
            foreach (MailMessage row in snap.QueryRange<long, MailMessage, (Guid, long, long)>(
                MailMessage.IndexByRecipientIdAndNegatedSentAtMsAndMailId,
                (state.characterId, long.MinValue, long.MinValue),
                (state.characterId, long.MaxValue, long.MaxValue)))
            {
                if (row.ExpiresAtMs > state.nowUnixMs && !row.IsRead)
                {
                    unread++;
                }
            }

            return unread;
        }));
    }

    /// <summary>Finds one non-expired mail in <paramref name="characterId"/>'s inbox.</summary>
    public Task<MailRecord?> FindAsync(Guid characterId, long mailId, long nowUnixMs, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_database.Read((characterId, mailId, nowUnixMs), static (snap, state) =>
            snap.TryFindByKey<long, MailMessage>(state.mailId, out MailMessage row) &&
            row.RecipientId == state.characterId &&
            row.ExpiresAtMs > state.nowUnixMs
                ? ToRecord(in row)
                : null));
    }

    /// <summary>Marks <paramref name="mailId"/> as read for <paramref name="characterId"/>.</summary>
    public Task<bool> MarkReadAsync(Guid characterId, long mailId, CancellationToken ct = default) =>
        _database.WriteAsync("mails", "UPDATE", (characterId, mailId), static (tx, state) =>
        {
            TableSet<long, MailMessage> table = tx.Table<long, MailMessage>();
            if (!table.TryFindByKey(state.mailId, out MailMessage row) || row.RecipientId != state.characterId)
            {
                return false;
            }

            row.IsRead = true;
            return table.Update(in row);
        }, ct);

    /// <summary>Deletes an empty mail owned by <paramref name="characterId"/>.</summary>
    public Task<MailResultCode> DeleteAsync(Guid characterId, long mailId, CancellationToken ct = default) =>
        _database.WriteAsync("mails", "DELETE", (characterId, mailId), static (tx, state) =>
        {
            TableSet<long, MailMessage> table = tx.Table<long, MailMessage>();
            if (!table.TryFindByKey(state.mailId, out MailMessage row) || row.RecipientId != state.characterId)
            {
                return MailResultCode.MailGone;
            }

            if (row.HasContents)
            {
                return MailResultCode.HasContents;
            }

            _ = table.Delete(state.mailId);
            return MailResultCode.Ok;
        }, ct);

    /// <summary>Delivers a system mail directly to a recipient inbox.</summary>
    public Task DeliverAsync(MailRecord mail, long nowUnixMs, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(mail);
        return _database.WriteAsync("mails", "INSERT", (mail, nowUnixMs), static (tx, state) =>
        {
            _ = tx.Table<long, MailMessage>().Insert(ToRow(state.mail, state.nowUnixMs));
        }, ct);
    }

    /// <summary>Sends player mail, checks daily limit and inbox capacity, and updates the sender's character row atomically.</summary>
    public Task<MailResultCode> SendAsync(MailSendCommit send, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(send);

        return _database.WriteAsync("mails", "INSERT", (db: _database, send), static (tx, state) =>
        {
            MailSendCommit s = state.send;
            state.db.ThrowIfTableBlocked("mail_send_days", "INSERT");
            state.db.ThrowIfTableBlocked("mails", "INSERT");
            state.db.ThrowIfTableBlocked("characters", "UPDATE");

            int day = (int)(s.NowUnixMs / DayMs);
            TableSet<Guid, MailSendDay> days = tx.Table<Guid, MailSendDay>();
            bool hasDay = days.TryFindByKey(s.Sender.Id, out MailSendDay dayRow);
            int nextSent = hasDay && day <= dayRow.Day ? dayRow.Sent + 1 : 1;
            if (nextSent > s.SendsPerDay)
            {
                if (!hasDay || day > dayRow.Day || nextSent != dayRow.Sent)
                {
                    days.Upsert(new MailSendDay
                    {
                        SenderId = s.Sender.Id,
                        Day = hasDay ? Math.Max(dayRow.Day, day) : day,
                        Sent = nextSent,
                    });
                }

                return MailResultCode.DailyLimit;
            }

            if (s.InboxSize <= 0)
            {
                return MailResultCode.InboxFull;
            }

            TableSet<long, MailMessage> mails = tx.Table<long, MailMessage>();
            int inboxCount = 0;
            foreach (MailMessage m in mails.QueryRange(
                MailMessage.IndexByRecipientIdAndNegatedSentAtMsAndMailId,
                (s.Mail.RecipientId, long.MinValue, long.MinValue),
                (s.Mail.RecipientId, long.MaxValue, long.MaxValue)))
            {
                if (m.ExpiresAtMs > s.NowUnixMs)
                {
                    inboxCount++;
                    if (inboxCount >= s.InboxSize)
                    {
                        return MailResultCode.InboxFull;
                    }
                }
            }

            days.Upsert(new MailSendDay
            {
                SenderId = s.Sender.Id,
                Day = hasDay ? Math.Max(dayRow.Day, day) : day,
                Sent = nextSent,
            });
            _ = mails.Insert(ToRow(s.Mail, s.NowUnixMs));
            CharacterStore.WriteBatch(tx, [s.Sender], ignoreMissing: false);
            return MailResultCode.Ok;
        }, ct);
    }

    /// <summary>Claims mail attachments and updates the claimer's character row atomically.</summary>
    public Task<MailResultCode> ClaimAsync(MailClaimCommit claim, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(claim);

        return _database.WriteAsync("mails", "UPDATE", (db: _database, claim), static (tx, state) =>
        {
            MailClaimCommit c = state.claim;
            state.db.ThrowIfTableBlocked("mails", "UPDATE");
            state.db.ThrowIfTableBlocked("characters", "UPDATE");

            TableSet<long, MailMessage> mails = tx.Table<long, MailMessage>();
            if (!mails.TryFindByKey(c.MailId, out MailMessage row) ||
                row.RecipientId != c.Claimer.Id ||
                !row.HasContents ||
                row.ExpiresAtMs <= c.NowUnixMs)
            {
                return MailResultCode.MailGone;
            }

            row.Gold = 0L;
            row.Items = PackItems([]);
            row.HasContents = false;
            row.IsRead = true;
            _ = mails.Update(in row);
            CharacterStore.WriteBatch(tx, [c.Claimer], ignoreMissing: false);
            return MailResultCode.Ok;
        }, ct);
    }

    private static MailMessage ToRow(MailRecord mail, long nowUnixMs) => new()
    {
        MailId = mail.MailId,
        SenderId = mail.SenderId,
        SenderName = mail.SenderName,
        RecipientId = mail.RecipientId,
        RecipientName = mail.RecipientName,
        Body = mail.Text,
        Gold = mail.Gold,
        Items = PackItems(mail.Items),
        HasContents = mail.HasContents,
        SentAtMs = nowUnixMs,
        NegatedSentAtMs = unchecked(-nowUnixMs),
        ExpiresAtMs = mail.ExpiresAtUnixMs,
        IsRead = mail.IsRead,
        Returned = mail.IsReturned,
    };

    private static MailRecord ToRecord(in MailMessage row) => new(
        row.MailId,
        row.SenderId,
        row.SenderName,
        row.RecipientId,
        row.RecipientName,
        row.Body,
        row.Gold,
        UnpackItems(row.Items, row.MailId),
        row.ExpiresAtMs,
        row.IsRead,
        row.Returned);

    private static byte[] PackItems(IReadOnlyList<ItemSlot> items)
    {
        if (items.Count == 0)
        {
            return [];
        }

        InventoryContainer box = new(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            box.SetSlot(i, items[i]);
        }

        return InventoryBinaryCodec.Serialize(box);
    }

    private static ItemSlot[] UnpackItems(byte[] blob, long mailId)
    {
        if (blob.Length == 0)
        {
            return [];
        }

        InventoryContainer box = new(MailLimits.MaxItems);
        if (!InventoryBinaryCodec.TryDeserializeInto(blob, box))
        {
            throw new InvalidDataException($"Corrupt mail attachments on mail {mailId}.");
        }

        List<ItemSlot> items = new(MailLimits.MaxItems);
        for (int i = 0; i < box.Capacity; i++)
        {
            ItemSlot item = box.GetSlot(i);
            if (!item.IsEmpty)
            {
                items.Add(item);
            }
        }

        return [.. items];
    }
}
