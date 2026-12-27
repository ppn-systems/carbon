// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Chat.S2C;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Chat (ADR-058): one pooled packet per send, shared by every recipient of that send.</summary>
internal sealed class ChatOutboundSink : IChatOutboundSink
{
    private readonly StreamSender _sender;

    public ChatOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendChatMessageEvent(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ChatChannel channel,
        ulong senderId,
        string senderName,
        string text,
        ulong serverTick,
        bool isOutgoing)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchChatMessageEventAsync(targets!, channel, senderId, senderName, text, serverTick, isOutgoing, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchSystemNoticeEventAsync(targets!, kind, args, noticeId, serverTick, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendChatSettingsChangedEvent(ulong connectionId, ushort worldFeeDiamonds)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchChatSettingsChangedEventAsync(conn, worldFeeDiamonds, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendBlockedListChangedEvent(ulong connectionId, string[] names)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchBlockedListChangedEventAsync(conn, names, _sender);
        }
    }

    private static async Task DispatchBlockedListChangedEventAsync(IConnection connection, string[] names, StreamSender sender)
    {
        try
        {
            using PacketScope<BlockedListChangedEvent> lease = PacketFactory<BlockedListChangedEvent>.Acquire();
            lease.Value.Names = names ?? [];
            await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(BlockedListChangedEvent), ex);
        }
    }

    private static async Task DispatchChatSettingsChangedEventAsync(IConnection connection, ushort worldFeeDiamonds, StreamSender sender)
    {
        try
        {
            using PacketScope<ChatSettingsChangedEvent> lease = PacketFactory<ChatSettingsChangedEvent>.Acquire();
            lease.Value.WorldFeeDiamonds = worldFeeDiamonds;
            await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ChatSettingsChangedEvent), ex);
        }
    }

    private static async Task DispatchChatMessageEventAsync(
        List<IConnection> targets,
        ChatChannel channel,
        ulong senderId,
        string senderName,
        string text,
        ulong serverTick,
        bool isOutgoing,
        StreamSender sender)
    {
        try
        {
            using PacketScope<ChatMessageEvent> lease = PacketFactory<ChatMessageEvent>.Acquire();
            ChatMessageEvent pkt = lease.Value;
            pkt.Channel = channel;
            pkt.SenderId = senderId;
            pkt.SenderName = senderName ?? string.Empty;
            pkt.Text = text ?? string.Empty;
            pkt.ServerTick = serverTick;
            pkt.IsOutgoing = isOutgoing;
            await sender.BroadcastAsync(targets, pkt, nameof(ChatMessageEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ChatMessageEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchSystemNoticeEventAsync(
        List<IConnection> targets,
        SystemNoticeKind kind,
        string[] args,
        uint noticeId,
        ulong serverTick,
        StreamSender sender)
    {
        try
        {
            using PacketScope<SystemNoticeEvent> lease = PacketFactory<SystemNoticeEvent>.Acquire();
            SystemNoticeEvent pkt = lease.Value;
            pkt.Kind = kind;
            pkt.Args = args ?? [];
            pkt.NoticeId = noticeId;
            pkt.ServerTick = serverTick;
            await sender.BroadcastAsync(targets, pkt, nameof(SystemNoticeEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(SystemNoticeEvent), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }
}
