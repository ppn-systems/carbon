// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Session;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.Mail.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Social;

/// <summary>Mail packets (ADR-110). The handlers only hand the request to <see cref="IMailService"/>, which replies.</summary>
[PacketHandler("Carbon.Items.Mail")]
public sealed class MailHandlers
{
    private const string Budget = "items:mail";

    private readonly IMailService _mail;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="MailHandlers"/> class.</summary>
    public MailHandlers(IMailService mail, ISessionTransportRegistry transports)
    {
        _mail = mail ?? throw new ArgumentNullException(nameof(mail));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x5120</c>. The unread count, or a page of the inbox.</summary>
    [PacketOpcode(ItemOpCode.ListMail)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleListMailAsync(IPacketContext<ListMail> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Copied before the first await: the pooled context may be recycled while suspended (audit TS-4).
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        ListMail p = context.Packet;
        (bool open, ushort page) = (p.Open, p.Page);
        await _mail.QueryAsync(connectionId, open, page).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x5122</c>. Sends a letter; the reply follows once it is saved.</summary>
    [PacketOpcode(ItemOpCode.SendMail)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 5)]
    public async ValueTask HandleSendMailAsync(IPacketContext<SendMail> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        SendMail p = context.Packet;
        MailLine[] lines = Array.ConvertAll(p.Items, static i => new MailLine(i.Slot, i.ItemId, i.Quantity));
        (string recipient, string text, long gold) = (p.Recipient, p.Text, p.Gold);
        await _mail.SendAsync(connectionId, recipient, text, gold, lines).ConfigureAwait(false);
    }

    /// <summary>Takes what a letter carries. The reply follows once it is saved.</summary>
    [PacketOpcode(ItemOpCode.ClaimMail)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleClaimMailAsync(IPacketContext<ClaimMail> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return _mail.ClaimAsync(connectionId, unchecked((long)context.Packet.MailId));
    }

    /// <summary>Deletes a letter. The reply follows once it is saved.</summary>
    [PacketOpcode(ItemOpCode.DeleteMail)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleDeleteMailAsync(IPacketContext<DeleteMail> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return _mail.DeleteAsync(connectionId, unchecked((long)context.Packet.MailId));
    }

    /// <summary>Marks a letter read. The reply follows once it is saved.</summary>
    [PacketOpcode(ItemOpCode.MarkMailRead)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 5, PolicyId = Budget)]
    public ValueTask HandleMarkMailReadAsync(IPacketContext<MarkMailRead> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        return _mail.MarkReadAsync(connectionId, unchecked((long)context.Packet.MailId));
    }
}
