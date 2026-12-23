// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;

namespace Carbon.Desktop.Hud.Mail;

/// <summary>The words of mail (ADR-110).</summary>
public static class MailText
{
    /// <summary>Gets what the client says about an answer, or <see langword="null"/> when it says nothing.</summary>
    public static string? Reply(MailReply reply) => reply.Result != MailResultCode.Ok
        ? GameText.Get(Error(reply.Result))
        : reply.Request switch
        {
            MailRequestKind.Send => GameText.Get("mail.done.sent"),
            MailRequestKind.Claim => GameText.Get("mail.done.claimed"),
            MailRequestKind.Delete => GameText.Get("mail.done.deleted"),
            MailRequestKind.Arrived => GameText.Get("mail.done.arrived"),
            MailRequestKind.Query or MailRequestKind.Read or _ => null,
        };

    /// <summary>Gets a gold amount with thousands separators.</summary>
    public static string Gold(long value) => value.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.');

    private static string Error(MailResultCode result) => result switch
    {
        MailResultCode.Unavailable => "mail.error.unavailable",
        MailResultCode.OutOfReach => "mail.error.out_of_reach",
        MailResultCode.UnknownRecipient => "mail.error.unknown_recipient",
        MailResultCode.OwnName => "mail.error.own_name",
        MailResultCode.Blocked => "mail.error.blocked",
        MailResultCode.Muted => "mail.error.muted",
        MailResultCode.DailyLimit => "mail.error.daily_limit",
        MailResultCode.InboxFull => "mail.error.inbox_full",
        MailResultCode.NotEnoughGold => "mail.error.not_enough_gold",
        MailResultCode.SlotChanged => "mail.error.slot_changed",
        MailResultCode.NotMailable => "mail.error.not_mailable",
        MailResultCode.BagFull => "mail.error.bag_full",
        MailResultCode.WalletFull => "mail.error.wallet_full",
        MailResultCode.MailGone => "mail.error.gone",
        MailResultCode.HasContents => "mail.error.has_contents",
        MailResultCode.StorageFailed => "mail.error.storage_failed",
        MailResultCode.Ok or MailResultCode.Invalid or _ => "mail.error.invalid",
    };
}
