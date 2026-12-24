// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Application.Persistence;
using Carbon.Contracts.Items;
using Carbon.Economy.Config;
using Carbon.Economy.Mail;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Mail;

/// <summary>
/// Mail (ADR-110). Every request runs off the tick: settle what ran out, let the world tick apply the player's side,
/// commit letter and character in one transaction, let the tick finish, then answer. No world lock is ever held here, and
/// no message or name is logged.
/// </summary>
public sealed partial class MailService : IMailService
{
    private const long DayMs = 86_400_000L;

    private readonly IMailStore _store;
    private readonly IMailWorld _world;
    private readonly IMailOutboundSink _sink;
    private readonly IChatModerationStore _moderation;
    private readonly ChatProfanityMask _mask;
    private readonly Func<MailConfig> _config;
    private readonly Func<string, ulong> _findOnline;
    private readonly TimeProvider _time;
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="MailService"/> class.</summary>
    /// <param name="store">Where letters are saved.</param>
    /// <param name="world">The world half of a step.</param>
    /// <param name="sink">Sends the answers.</param>
    /// <param name="moderation">The saved block lists and mutes (ADR-058).</param>
    /// <param name="maskedWords">The chat filter's words.</param>
    /// <param name="config">The mail terms.</param>
    /// <param name="findOnline">Gets the connection of an online character by name, or 0.</param>
    /// <param name="logger">Log.</param>
    /// <param name="time">Clock.</param>
    public MailService(
        IMailStore store,
        IMailWorld world,
        IMailOutboundSink sink,
        IChatModerationStore moderation,
        IReadOnlyList<string> maskedWords,
        Func<MailConfig> config,
        Func<string, ulong> findOnline,
        ILogger logger,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(maskedWords);
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        _moderation = moderation ?? throw new ArgumentNullException(nameof(moderation));
        _mask = new ChatProfanityMask(maskedWords);
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _findOnline = findOnline ?? throw new ArgumentNullException(nameof(findOnline));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async ValueTask QueryAsync(ulong connectionId, bool open, int page)
    {
        try
        {
            if (page < 0)
            {
                this.Notice(connectionId, MailRequestKind.Query, MailResultCode.Invalid);
                return;
            }

            MailTicket who = await this.IdentifyAsync(connectionId, atMailbox: open).ConfigureAwait(false);
            if (who.Result != MailResultCode.Ok)
            {
                this.Notice(connectionId, MailRequestKind.Query, who.Result);
                return;
            }

            MailConfig config = _config();
            long now = await this.SweepAsync(config).ConfigureAwait(false);
            if (!open)
            {
                int unread = await _store.CountUnreadAsync(who.CharacterId, now).ConfigureAwait(false);
                this.Notice(connectionId, MailRequestKind.Query, MailResultCode.Ok, 0L, unread);
                return;
            }

            MailInbox inbox = await _store.ListAsync(who.CharacterId, page, MailLimits.PageSize, now).ConfigureAwait(false);
            _sink.SendMailPage(
                connectionId, page, inbox, new MailPostageTerms(config.Postage, config.PostagePerItem, (byte)config.GoldPercent, config.MaxGold), now);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_logger, MailRequestKind.Query, ex);
            this.Notice(connectionId, MailRequestKind.Query, MailResultCode.StorageFailed);
        }
    }

    /// <inheritdoc/>
    public async ValueTask SendAsync(ulong connectionId, string recipient, string text, long gold, IReadOnlyList<MailLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        try
        {
            MailConfig config = _config();
            string message = string.Empty;
            if (!ChatTextSanitizer.TryCleanName(recipient, MailLimits.MaxNameLength, out string name) ||
                lines.Count > MailLimits.MaxItems || gold < 0L || gold > config.MaxGold ||
                (!string.IsNullOrWhiteSpace(text) && !ChatTextSanitizer.TryClean(text, MailLimits.MaxTextLength, out message)))
            {
                this.Notice(connectionId, MailRequestKind.Send, MailResultCode.Invalid);
                return;
            }

            MailTicket who = await this.IdentifyAsync(connectionId, atMailbox: true).ConfigureAwait(false);
            if (who.Result != MailResultCode.Ok)
            {
                this.Notice(connectionId, MailRequestKind.Send, who.Result);
                return;
            }

            long now = await this.SweepAsync(config).ConfigureAwait(false);
            MailRecipient? to = await _store.FindRecipientAsync(name).ConfigureAwait(false);
            (MailResultCode refusal, bool blocked) = await this.CheckRecipientAsync(who, to, message.Length > 0, now).ConfigureAwait(false);
            if (refusal != MailResultCode.Ok)
            {
                this.Notice(connectionId, MailRequestKind.Send, refusal);
                return;
            }

            MailTicket ticket = new()
            {
                ConnectionId = connectionId,
                Kind = MailRequestKind.Send,
                AtMailbox = true,
                Lines = lines,
                Gold = gold,
                Postage = MailRules.Postage(config, lines.Count, gold),
                Counterparty = to!.CharacterId,
            };
            long id = Random.Shared.NextInt64(1L, long.MaxValue);
            MailResultCode result = await this.RunAsync(
                ticket,
                at => new MailRecord(
                    id,
                    ticket.CharacterId,
                    ticket.CharacterName,
                    to.CharacterId,
                    to.Name,
                    _mask.Apply(message),
                    gold,
                    ticket.Moved,
                    at + (config.KeepDays * DayMs)),
                config,
                // A block answers as a full mailbox does, on the same path, so the sender cannot tell them apart.
                blocked ? 0 : config.InboxSize).ConfigureAwait(false);
            if (result == MailResultCode.Ok)
            {
                LogSent(_logger, ticket.CharacterId, to.CharacterId, id, ticket.Moved.Length, gold, ticket.Postage);
            }

            // A refused send names no letter.
            await this.AnswerAsync(ticket, result, result == MailResultCode.Ok ? id : 0L).ConfigureAwait(false);
            if (result == MailResultCode.Ok)
            {
                await this.TellRecipientAsync(to, id).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_logger, MailRequestKind.Send, ex);
            this.Notice(connectionId, MailRequestKind.Send, MailResultCode.StorageFailed);
        }
    }

    /// <inheritdoc/>
    public async ValueTask CommandAsync(ulong connectionId, MailRequestKind action, long mailId)
    {
        if (action is not (MailRequestKind.Claim or MailRequestKind.Delete or MailRequestKind.Read))
        {
            this.Notice(connectionId, action, MailResultCode.Invalid);
            return;
        }

        try
        {
            MailTicket who = await this.IdentifyAsync(connectionId, atMailbox: true).ConfigureAwait(false);
            if (who.Result != MailResultCode.Ok)
            {
                this.Notice(connectionId, action, who.Result, mailId);
                return;
            }

            MailConfig config = _config();
            long now = await this.SweepAsync(config).ConfigureAwait(false);
            if (action != MailRequestKind.Claim)
            {
                MailResultCode done = action == MailRequestKind.Delete
                    ? await _store.DeleteAsync(who.CharacterId, mailId).ConfigureAwait(false)
                    : await _store.MarkReadAsync(who.CharacterId, mailId).ConfigureAwait(false) ? MailResultCode.Ok : MailResultCode.MailGone;
                who = new MailTicket { ConnectionId = connectionId, Kind = action, CharacterId = who.CharacterId };
                await this.AnswerAsync(who, done, mailId).ConfigureAwait(false);
                return;
            }

            MailRecord? mail = await _store.FindAsync(who.CharacterId, mailId, now).ConfigureAwait(false);
            if (mail is null || !mail.HasContents)
            {
                this.Notice(connectionId, action, MailResultCode.MailGone, mailId);
                return;
            }

            MailTicket ticket = new()
            {
                ConnectionId = connectionId,
                Kind = action,
                AtMailbox = true,
                Mail = mail,
                Counterparty = mail.SenderId,
            };
            MailResultCode result = await this.RunAsync(ticket, _ => mail, config, config.InboxSize).ConfigureAwait(false);
            if (result == MailResultCode.Ok)
            {
                LogClaimed(_logger, ticket.CharacterId, mailId, mail.Items.Length, mail.Gold);
            }

            await this.AnswerAsync(ticket, result, mailId).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_logger, action, ex);
            this.Notice(connectionId, action, MailResultCode.StorageFailed, mailId);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Mail {Request} failed.")]
    private static partial void LogFailure(ILogger logger, MailRequestKind request, Exception ex);

    // One line per completed transaction, as ADR-059 D8: ids and amounts only.
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Mail sent: character {SenderId} to {RecipientId}, letter {MailId}, stacks {Stacks}, gold {Gold}, postage {Postage}.")]
    private static partial void LogSent(ILogger logger, Guid senderId, Guid recipientId, long mailId, int stacks, long gold, long postage);

    [LoggerMessage(Level = LogLevel.Information, Message = "Mail claimed: character {CharacterId}, letter {MailId}, stacks {Stacks}, gold {Gold}.")]
    private static partial void LogClaimed(ILogger logger, Guid characterId, long mailId, int stacks, long gold);

    private async Task<MailTicket> IdentifyAsync(ulong connectionId, bool atMailbox)
    {
        MailTicket who = new() { ConnectionId = connectionId, Kind = MailRequestKind.Query, AtMailbox = atMailbox };
        await _world.PrepareMailAsync(who).ConfigureAwait(false);
        return who;
    }

    private async Task<long> SweepAsync(MailConfig config)
    {
        long now = this.Now();
        await _store.ExpireAsync(now, config.KeepDays * DayMs).ConfigureAwait(false);
        return now;
    }

    private async Task<(MailResultCode Refusal, bool Blocked)> CheckRecipientAsync(MailTicket sender, MailRecipient? to, bool hasText, long now)
    {
        if (to is null)
        {
            return (MailResultCode.UnknownRecipient, false);
        }

        if (to.CharacterId == sender.CharacterId)
        {
            return (MailResultCode.OwnName, false);
        }

        bool blocked = false;
        ChatModerationRecord? theirs = await _moderation.LoadAsync(to.CharacterId).ConfigureAwait(false);
        if (theirs is not null)
        {
            for (int i = 0; i < theirs.BlockedNames.Count; i++)
            {
                blocked |= string.Equals(theirs.BlockedNames[i], sender.CharacterName, StringComparison.OrdinalIgnoreCase);
            }
        }

        // A mute stops words, not parcels (D2).
        ChatModerationRecord? own = hasText ? await _moderation.LoadAsync(sender.CharacterId).ConfigureAwait(false) : null;
        return (own is not null && own.MutedUntilUtc.ToUnixTimeMilliseconds() > now ? MailResultCode.Muted : MailResultCode.Ok, blocked);
    }

    private async Task<MailResultCode> RunAsync(MailTicket ticket, Func<long, MailRecord> mail, MailConfig config, int inboxSize)
    {
        await _world.PrepareMailAsync(ticket).ConfigureAwait(false);
        if (ticket.Result != MailResultCode.Ok)
        {
            return ticket.Result;
        }

        MailResultCode result = MailResultCode.StorageFailed;
        try
        {
            await ticket.PriorWrites.ConfigureAwait(false);
            long now = this.Now();
            MailCommit commit = new(
                Guid.NewGuid(), ticket.Kind, ticket.Character!, mail(now), ticket.CharacterId, config.SendsPerDay, inboxSize, now);
            result = await this.CommitAsync(commit).ConfigureAwait(false);
        }
        finally
        {
            await _world.CompleteMailAsync(ticket, result == MailResultCode.Ok).ConfigureAwait(false);
        }

        return result;
    }

    /// <summary>Commits, and finds out what happened when the answer is lost.</summary>
    private async Task<MailResultCode> CommitAsync(MailCommit commit)
    {
        try
        {
            return await _store.CommitAsync(commit).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_logger, commit.Kind, ex);
        }

        bool committed = await LostAnswerCommit.ResolveAsync(
            () => _store.IsCommittedAsync(commit.OperationId), ex => LogFailure(_logger, commit.Kind, ex), _time).ConfigureAwait(false);
        return committed ? MailResultCode.Ok : MailResultCode.StorageFailed;
    }

    // The change is saved: a failed count must not turn the answer into "nothing moved".
    private async Task AnswerAsync(MailTicket ticket, MailResultCode result, long mailId)
    {
        int unread = 0;
        try
        {
            unread = await _store.CountUnreadAsync(ticket.CharacterId, this.Now()).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_logger, ticket.Kind, ex);
        }

        this.Notice(ticket.ConnectionId, ticket.Kind, result, mailId, unread);
    }

    private async Task TellRecipientAsync(MailRecipient to, long mailId)
    {
        ulong connectionId = _findOnline(to.Name);
        if (connectionId == 0UL)
        {
            return;
        }

        try
        {
            int unread = await _store.CountUnreadAsync(to.CharacterId, this.Now()).ConfigureAwait(false);
            this.Notice(connectionId, MailRequestKind.Arrived, MailResultCode.Ok, mailId, unread);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogFailure(_logger, MailRequestKind.Arrived, ex);
        }
    }

    private long Now() => _time.GetUtcNow().ToUnixTimeMilliseconds();

    private void Notice(ulong connectionId, MailRequestKind request, MailResultCode result, long mailId = 0L, int unread = 0) =>
        _sink.SendMailNotice(connectionId, request, result, mailId, unread);
}
