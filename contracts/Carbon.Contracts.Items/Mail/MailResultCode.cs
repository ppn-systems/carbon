// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Mail;

/// <summary>The outcome of a mail request (ADR-110). Values are stable on the wire.</summary>
public enum MailResultCode : byte
{
    /// <summary>The request was done.</summary>
    Ok = 0,

    /// <summary>Not now: dead, in a trade or another request is still saving.</summary>
    Unavailable = 1,

    /// <summary>No mailbox within reach.</summary>
    OutOfReach = 2,

    /// <summary>The request makes no sense.</summary>
    Invalid = 3,

    /// <summary>No character has that name.</summary>
    UnknownRecipient = 4,

    /// <summary>A letter to oneself.</summary>
    OwnName = 5,

    /// <summary>Unused: the server answers a blocked sender with <see cref="InboxFull"/>, so a block stays hidden.</summary>
    Blocked = 6,

    /// <summary>A muted player sends no message.</summary>
    Muted = 7,

    /// <summary>The sender used the letters of the day.</summary>
    DailyLimit = 8,

    /// <summary>The recipient's inbox is full.</summary>
    InboxFull = 9,

    /// <summary>Not enough gold for postage and attached gold.</summary>
    NotEnoughGold = 10,

    /// <summary>A bag slot no longer holds what was chosen.</summary>
    SlotChanged = 11,

    /// <summary>Perishable items cannot be mailed.</summary>
    NotMailable = 12,

    /// <summary>The attached items do not fit in the bag.</summary>
    BagFull = 13,

    /// <summary>The attached gold does not fit in the wallet.</summary>
    WalletFull = 14,

    /// <summary>The letter is gone or already emptied.</summary>
    MailGone = 15,

    /// <summary>A letter with items or gold cannot be deleted.</summary>
    HasContents = 16,

    /// <summary>The database could not be written; nothing changed.</summary>
    StorageFailed = 17,
}
