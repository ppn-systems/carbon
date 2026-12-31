// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Mail;
using Carbon.Application.Chat.Moderation;
using Carbon.Application.Data.Stores.Economy;
using Carbon.Application.Mail.Requests;
using Carbon.Contracts.Items.Mail;

namespace Carbon.Application.Mail.Delivery;

/// <summary>Who may be written to (D2): not oneself, not with words while muted, and a block fills the mailbox.</summary>
internal sealed class MailRecipients(MailStore store, ChatModerationReader moderation)
{
    /// <summary>Finds <paramref name="name"/> and says whether the sender may write to them.</summary>
    public async Task<MailAddressee> FindAsync(MailAsker sender, string name, bool hasText)
    {
        MailRecipient? to = await store.FindRecipientAsync(name).ConfigureAwait(false);
        if (to is null)
        {
            return new MailAddressee(MailResultCode.UnknownRecipient);
        }

        if (to.CharacterId == sender.CharacterId)
        {
            return new MailAddressee(MailResultCode.OwnName);
        }

        bool blocked = false;
        ChatModerationRecord theirs = await moderation.ReadAsync(to.CharacterId).ConfigureAwait(false);
        for (int i = 0; i < theirs.BlockedNames.Count; i++)
        {
            blocked |= string.Equals(theirs.BlockedNames[i], sender.Name, StringComparison.OrdinalIgnoreCase);
        }

        // A mute stops words, not parcels (D2).
        ChatModerationRecord? own = hasText ? await moderation.ReadAsync(sender.CharacterId).ConfigureAwait(false) : null;
        MailResultCode refusal = own is not null && own.MutedUntilUtc.ToUnixTimeMilliseconds() > sender.NowUnixMs
            ? MailResultCode.Muted
            : MailResultCode.Ok;

        // A block answers as a full mailbox does, on the same path, so the sender cannot tell them apart.
        return new MailAddressee(refusal, to, blocked ? 0 : sender.Config.InboxSize);
    }
}
