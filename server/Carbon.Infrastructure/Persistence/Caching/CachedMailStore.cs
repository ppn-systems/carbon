// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Contracts.Items;

namespace Carbon.Infrastructure.Persistence.Caching;

/// <summary>Keeps <see cref="CachedCharacterStore"/> right around a mail commit, which writes the character row itself.</summary>
public sealed class CachedMailStore : IMailStore
{
    private readonly IMailStore _inner;
    private readonly CachedCharacterStore _characters;

    /// <summary>Initializes a new instance of the <see cref="CachedMailStore"/> class.</summary>
    /// <param name="inner">The database store.</param>
    /// <param name="characters">The character cache to keep right.</param>
    public CachedMailStore(IMailStore inner, CachedCharacterStore characters)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _characters = characters ?? throw new ArgumentNullException(nameof(characters));
    }

    /// <inheritdoc/>
    public Task ExpireAsync(long nowUnixMs, long keepMs, CancellationToken ct = default) => _inner.ExpireAsync(nowUnixMs, keepMs, ct);

    /// <inheritdoc/>
    public Task<MailRecipient?> FindRecipientAsync(string name, CancellationToken ct = default) => _inner.FindRecipientAsync(name, ct);

    /// <inheritdoc/>
    public Task<MailInbox> ListAsync(Guid characterId, int page, int pageSize, long nowUnixMs, CancellationToken ct = default) =>
        _inner.ListAsync(characterId, page, pageSize, nowUnixMs, ct);

    /// <inheritdoc/>
    public Task<int> CountUnreadAsync(Guid characterId, long nowUnixMs, CancellationToken ct = default) =>
        _inner.CountUnreadAsync(characterId, nowUnixMs, ct);

    /// <inheritdoc/>
    public Task<MailRecord?> FindAsync(Guid characterId, long mailId, long nowUnixMs, CancellationToken ct = default) =>
        _inner.FindAsync(characterId, mailId, nowUnixMs, ct);

    /// <inheritdoc/>
    public Task<bool> MarkReadAsync(Guid characterId, long mailId, CancellationToken ct = default) =>
        _inner.MarkReadAsync(characterId, mailId, ct);

    /// <inheritdoc/>
    public Task<MailResultCode> DeleteAsync(Guid characterId, long mailId, CancellationToken ct = default) =>
        _inner.DeleteAsync(characterId, mailId, ct);

    /// <inheritdoc/>
    public Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default) => _inner.IsCommittedAsync(operationId, ct);

    /// <inheritdoc/>
    public Task DeliverAsync(MailRecord mail, long nowUnixMs, CancellationToken ct = default) => _inner.DeliverAsync(mail, nowUnixMs, ct);

    /// <inheritdoc/>
    public Task<MailResultCode> CommitAsync(MailCommit commit, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(commit);
        return _characters.CommitThroughAsync(commit.Character, () => _inner.CommitAsync(commit, ct), static result => result == MailResultCode.Ok);
    }
}
