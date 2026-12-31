// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Social.Mail;

/// <summary>What the pointer is over in the mail window.</summary>
public enum MailTarget
{
    /// <summary>Nothing that reacts.</summary>
    None,

    /// <summary>The close button.</summary>
    Close,

    /// <summary>A tab; the index is the tab.</summary>
    Tab,

    /// <summary>A letter of the list.</summary>
    Letter,

    /// <summary>The claim button.</summary>
    Claim,

    /// <summary>The delete button of a letter with nothing left to claim.</summary>
    Delete,

    /// <summary>The previous page button.</summary>
    Previous,

    /// <summary>The next page button.</summary>
    Next,

    /// <summary>The recipient box.</summary>
    Recipient,

    /// <summary>The message box.</summary>
    Message,

    /// <summary>The gold box.</summary>
    Gold,

    /// <summary>A bag slot; the index is the slot.</summary>
    BagSlot,

    /// <summary>An attached stack; the index is its place.</summary>
    Attached,

    /// <summary>The send button.</summary>
    Send,

    /// <summary>The reply button of the opened letter.</summary>
    Reply,
}
