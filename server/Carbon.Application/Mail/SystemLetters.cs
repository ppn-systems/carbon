// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Application.Data.Stores.Economy;
using Carbon.Application.Mail.Delivery;
using Carbon.Application.World.Rift;
using Carbon.Economy.Config;
using Carbon.Economy.Mail;
using Carbon.Items.Containers;

namespace Carbon.Application.Mail;

/// <summary>Letters from the game (ADR-120 D3).</summary>
public sealed class SystemLetters : ISystemMail
{
    private readonly MailStore _store;
    private readonly MailNews _news;
    private readonly Func<MailConfig> _config;
    private readonly TimeProvider _time;

    internal SystemLetters(MailStore store, MailNews news, Func<MailConfig> config, TimeProvider time)
    {
        _store = store;
        _news = news;
        _config = config;
        _time = time;
    }

    /// <inheritdoc/>
    public async Task DeliverAsync(Guid characterId, string characterName, ItemSlot[] items, CancellationToken ct = default)
    {
        long now = _time.GetUtcNow().ToUnixTimeMilliseconds();
        long id = Random.Shared.NextInt64(1L, long.MaxValue);

        // Both names are empty, which the client reads as the game's: a letter nobody collects "returns" to its owner once,
        // swapping the two, and still says so.
        MailRecord mail = new(
            id, characterId, string.Empty, characterId, string.Empty, string.Empty, 0L, items, MailRules.ExpiresAt(_config(), now));
        await _store.DeliverAsync(mail, now, ct).ConfigureAwait(false);
        await _news.ArrivedAsync(new MailRecipient(characterId, characterName)).ConfigureAwait(false);
    }
}
