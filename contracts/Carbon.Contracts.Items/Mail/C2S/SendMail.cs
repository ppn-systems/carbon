// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Items.Mail.S2C;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Serialization;
using Nalix.Codec.DataFrames;

namespace Carbon.Contracts.Items.Mail.C2S;

/// <summary>Sends a letter from a mailbox (ADR-110 D2). Answered by a <see cref="MailNoticeEvent"/> once saved.</summary>
[Packet]
[GenerateFormatter]
[SerializePackable(SerializeLayout.Explicit)]
public sealed partial class SendMail : PacketBase<SendMail>, IPacketStaticOpcode, IPacketValidatable
{
    /// <summary>Longest recipient name.</summary>
    public const int MaxRecipient = MailLimits.MaxNameLength;

    /// <summary>Longest message.</summary>
    public const int MaxText = MailLimits.MaxTextLength;

    /// <summary>Most stacks one letter carries.</summary>
    public const int MaxItems = MailLimits.MaxItems;

    /// <inheritdoc/>
    public static ushort StaticOpCode => ItemOpCode.SendMail;

    /// <summary>Character name of the recipient.</summary>
    [SerializeOrder(0)]
    public string Recipient { get; set; } = string.Empty;

    /// <summary>Message; may be empty.</summary>
    [SerializeOrder(1)]
    public string Text { get; set; } = string.Empty;

    /// <summary>Gold attached.</summary>
    [SerializeOrder(2)]
    public long Gold { get; set; }

    /// <summary>The stacks attached, from the bag.</summary>
    [SerializeOrder(3)]
    public BagItemWire[] Items { get; set; } = [];

    /// <inheritdoc/>
    public bool Validate([NotNullWhen(false)] out string? failureReason)
    {
        bool fits = WireBounds.Text(this.Recipient, MaxRecipient)
            && WireBounds.Text(this.Text, MaxText)
            && WireBounds.Rows(this.Items, MaxItems);
        failureReason = fits ? null : "SendMail is out of its bounds.";
        return fits;
    }
}
