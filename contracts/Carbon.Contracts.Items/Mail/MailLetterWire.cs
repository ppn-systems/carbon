// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Items;
using Nalix.Abstractions.Serialization;

namespace Carbon.Contracts.Items.Mail;

/// <summary>One letter of an inbox (ADR-110).</summary>
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public partial record struct MailLetterWire
{
    /// <summary>Letter id.</summary>
    [SerializeOrder(0)]
    public ulong MailId { get; set; }

    /// <summary>Whether it was opened.</summary>
    [SerializeOrder(1)]
    public bool IsRead { get; set; }

    /// <summary>Whether it came back to the one who sent it.</summary>
    [SerializeOrder(2)]
    public bool IsReturned { get; set; }

    /// <summary>Who wrote it; for a returned one, who did not collect it.</summary>
    [SerializeOrder(3)]
    public string SenderName { get; set; }

    /// <summary>The message.</summary>
    [SerializeOrder(4)]
    public string Text { get; set; }

    /// <summary>Unclaimed gold.</summary>
    [SerializeOrder(5)]
    public long Gold { get; set; }

    /// <summary>Seconds until the letter expires.</summary>
    [SerializeOrder(6)]
    public int SecondsLeft { get; set; }

    /// <summary>Unclaimed stacks.</summary>
    [SerializeOrder(7)]
    public ItemStackWire[] Items { get; set; }
}
