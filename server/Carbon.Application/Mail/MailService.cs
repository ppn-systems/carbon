// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Data.Stores.Economy;
using Carbon.Application.Mail.Delivery;
using Carbon.Application.Mail.Requests;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Items.Mail;
using Carbon.Economy.Config;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Mail;

/// <summary>
/// Mail (ADR-110): builds its parts and hands each request to the one that serves it. Every request runs off the tick, no
/// world lock is ever held here, and no message or name is logged.
/// </summary>
public sealed class MailService : IMailService
{
    private readonly MailSending _sending;
    private readonly MailboxRequests _mailbox;
    private readonly MailNews _news;
    private readonly Func<MailConfig> _config;

    /// <summary>Initializes a new instance of the <see cref="MailService"/> class.</summary>
    /// <param name="store">Where letters are saved.</param>
    /// <param name="world">The world half of a step.</param>
    /// <param name="post">How players are reached.</param>
    /// <param name="chat">What the chat rules say about words.</param>
    /// <param name="config">The mail terms.</param>
    /// <param name="logger">Log.</param>
    /// <param name="time">Clock.</param>
    public MailService(
        MailStore store,
        IPreparedStepWorld<MailTicket> world,
        MailPost post,
        MailChatRules chat,
        Func<MailConfig> config,
        ILogger logger,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(post);
        ArgumentNullException.ThrowIfNull(chat);
        ArgumentNullException.ThrowIfNull(logger);
        _config = config ?? throw new ArgumentNullException(nameof(config));
        TimeProvider clock = time ?? TimeProvider.System;
        _news = new MailNews(store, post, logger, clock);
        MailRequestGate gate = new(store, world, _news, config, logger, clock);
        MailStep step = new(world, logger, clock);
        _sending = new MailSending(
            gate, new MailRecipients(store, chat.Moderation), step, store, _news, new ChatProfanityMask(chat.MaskedWords), logger);
        _mailbox = new MailboxRequests(gate, step, store, _news, logger);
        this.Letters = new SystemLetters(store, _news, config, clock);
    }

    /// <summary>Gets the letters the game itself sends.</summary>
    public SystemLetters Letters { get; }

    /// <inheritdoc/>
    public ValueTask QueryAsync(ulong connectionId, bool open, int page)
    {
        if (page < 0)
        {
            _news.Notice(connectionId, MailRequestKind.Query, MailResultCode.Invalid);
            return ValueTask.CompletedTask;
        }

        return _mailbox.QueryAsync(connectionId, open, page);
    }

    /// <inheritdoc/>
    public ValueTask SendAsync(ulong connectionId, string recipient, string text, long gold, IReadOnlyList<MailLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return _sending.SendAsync(connectionId, recipient, text, gold, lines, _config());
    }

    /// <inheritdoc/>
    public ValueTask ClaimAsync(ulong connectionId, long mailId) => _mailbox.ClaimAsync(connectionId, mailId);

    /// <inheritdoc/>
    public ValueTask DeleteAsync(ulong connectionId, long mailId) => _mailbox.DeleteAsync(connectionId, mailId);

    /// <inheritdoc/>
    public ValueTask MarkReadAsync(ulong connectionId, long mailId) => _mailbox.ReadAsync(connectionId, mailId);
}
