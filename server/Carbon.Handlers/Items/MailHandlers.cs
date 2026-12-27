// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Session;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Items.Mail.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Items;

/// <summary>Mail packets (ADR-110). The handlers only hand the request to <see cref="IMailService"/>, which replies.</summary>
[PacketHandler("Carbon.Items.Mail")]
public sealed class MailHandlers
{
    private readonly IMailService _mail;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="MailHandlers"/> class.</summary>
    public MailHandlers(IMailService mail, ISessionTransportRegistry transports)
    {
        _mail = mail ?? throw new ArgumentNullException(nameof(mail));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x5120</c>. The unread count, or a page of the inbox.</summary>
    [PacketOpcode(ItemOpCode.MailQuery)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleMailQueryAsync(IPacketContext<MailQuery> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Copied before the first await: the pooled context may be recycled while suspended (audit TS-4).
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        MailQuery p = context.Packet;
        (bool open, ushort page) = (p.Open, p.Page);
        await _mail.QueryAsync(connectionId, open, page).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x5122</c>. Sends a letter; the reply follows once it is saved.</summary>
    [PacketOpcode(ItemOpCode.MailSend)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleMailSendAsync(IPacketContext<MailSend> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        MailSend p = context.Packet;
        ushort[] slots = p.BagSlots ?? [];
        ushort[] ids = p.ItemIds ?? [];
        int[] quantities = p.Quantities ?? [];

        // Lengths that disagree or exceed the limit become one line too many, which the service refuses.
        bool sound = slots.Length <= MailLimits.MaxItems && ids.Length == slots.Length && quantities.Length == slots.Length;
        MailLine[] lines = new MailLine[sound ? slots.Length : MailLimits.MaxItems + 1];
        for (int i = 0; sound && i < lines.Length; i++)
        {
            lines[i] = new MailLine(slots[i], ids[i], quantities[i]);
        }

        (string recipient, string text, long gold) = (p.Recipient ?? string.Empty, p.Text ?? string.Empty, p.Gold);
        await _mail.SendAsync(connectionId, recipient, text, gold, lines).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x5124</c>. Claims, deletes or marks a letter read; the reply follows once it is saved.</summary>
    [PacketOpcode(ItemOpCode.MailCommand)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5)]
    public async ValueTask HandleMailCommandAsync(IPacketContext<MailCommand> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        MailCommand p = context.Packet;
        (MailRequestKind action, ulong id) = (p.Action, p.Id);
        await _mail.CommandAsync(connectionId, action, unchecked((long)id)).ConfigureAwait(false);
    }
}
