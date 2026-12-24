// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Application.World.Rift;
using Carbon.Economy.Config;
using Carbon.Items.Containers;

namespace Carbon.Application.Mail;

/// <summary>Letters from the game (ADR-120 D3).</summary>
public sealed partial class MailService : ISystemMail
{
    /// <inheritdoc/>
    public async Task DeliverAsync(Guid characterId, string characterName, ItemSlot[] items, CancellationToken ct = default)
    {
        MailConfig config = _config();
        long now = this.Now();
        long id = Random.Shared.NextInt64(1L, long.MaxValue);

        // Both names are empty, which the client reads as the game's: a letter nobody collects "returns" to its owner once,
        // swapping the two, and still says so.
        MailRecord mail = new(id, characterId, string.Empty, characterId, string.Empty, string.Empty, 0L, items, now + (config.KeepDays * DayMs));
        await _store.DeliverAsync(mail, now, ct).ConfigureAwait(false);
        await this.TellRecipientAsync(new MailRecipient(characterId, characterName), id).ConfigureAwait(false);
    }
}
