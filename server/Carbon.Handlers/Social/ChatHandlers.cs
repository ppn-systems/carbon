// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Session;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Chat.C2S;
using Carbon.Contracts.Social.Notices.C2S;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;

namespace Carbon.Handlers.Social;

/// <summary>
/// Chat packets (ADR-058). The handlers only hand the packet to the part of chat that owns them, which answers refusals with
/// system notices; the packet-level rate limits here are a coarse flood guard above chat's own per-channel token buckets.
/// </summary>
[PacketHandler("Carbon.Social")]
public sealed class ChatHandlers
{
    private readonly IChatService _chat;
    private readonly IChatBlockRequests _blocks;
    private readonly IOfferAnswers _offers;
    private readonly ISessionTransportRegistry _transports;

    /// <summary>Initializes a new instance of the <see cref="ChatHandlers"/> class.</summary>
    /// <param name="chat">Routes chat lines.</param>
    /// <param name="blocks">Blocks and unblocks players.</param>
    /// <param name="offers">Takes answers to offers.</param>
    /// <param name="transports">Resolves the logical connection of a packet.</param>
    public ChatHandlers(IChatService chat, IChatBlockRequests blocks, IOfferAnswers offers, ISessionTransportRegistry transports)
    {
        _chat = chat ?? throw new ArgumentNullException(nameof(chat));
        _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
        _offers = offers ?? throw new ArgumentNullException(nameof(offers));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x7000</c>. Routes one chat line.</summary>
    /// <param name="context">The packet context.</param>
    /// <returns>A task that completes when the line was routed or refused.</returns>
    [PacketOpcode(SocialOpCode.SendChatLine)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 10)]
    public async ValueTask HandleSendChatLineAsync(IPacketContext<SendChatLine> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while suspended (audit TS-4).
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        SendChatLine p = context.Packet;
        ChatChannel channel = p.Channel;
        string targetName = p.TargetName;
        string text = p.Text;
        await _chat.SubmitAsync(connectionId, channel, targetName, text).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x7002</c>. Blocks or unblocks a player.</summary>
    /// <param name="context">The packet context.</param>
    /// <returns>A task that completes when the change was applied.</returns>
    [PacketOpcode(SocialOpCode.SetPlayerBlocked)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(10, 10)]
    public async ValueTask HandleSetPlayerBlockedAsync(IPacketContext<SetPlayerBlocked> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        SetPlayerBlocked p = context.Packet;
        string targetName = p.TargetName;
        bool block = p.Block;
        await _blocks.SetBlockedAsync(connectionId, targetName, block).ConfigureAwait(false);
    }

    /// <summary>Opcode <c>0x7040</c>. Answers a system notice offer.</summary>
    /// <param name="context">The packet context.</param>
    /// <returns>A completed task.</returns>
    [PacketOpcode(SocialOpCode.AnswerSystemNotice)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(20, 10)]
    public ValueTask HandleAnswerSystemNoticeAsync(IPacketContext<AnswerSystemNotice> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        _offers.Answer(connectionId, context.Packet.NoticeId, context.Packet.Accept);
        return ValueTask.CompletedTask;
    }
}
