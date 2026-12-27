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
    public void SendChatMessage(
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
            _ = DispatchChatMessageAsync(targets!, channel, senderId, senderName, text, serverTick, isOutgoing, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendSystemNotice(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick)
    {
        if (_sender.TryCollectTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchSystemNoticeAsync(targets!, kind, args, noticeId, serverTick, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendChatSettings(ulong connectionId, ushort worldFeeDiamonds)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchChatSettingsAsync(conn, worldFeeDiamonds, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendBlockedList(ulong connectionId, string[] names)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchBlockedListAsync(conn, names, _sender);
        }
    }

    private static async Task DispatchBlockedListAsync(IConnection connection, string[] names, StreamSender sender)
    {
        try
        {
            using PacketScope<BlockedList> lease = PacketFactory<BlockedList>.Acquire();
            lease.Value.Names = names ?? [];
            await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(BlockedList), ex);
        }
    }

    private static async Task DispatchChatSettingsAsync(IConnection connection, ushort worldFeeDiamonds, StreamSender sender)
    {
        try
        {
            using PacketScope<ChatSettings> lease = PacketFactory<ChatSettings>.Acquire();
            lease.Value.WorldFeeDiamonds = worldFeeDiamonds;
            await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ChatSettings), ex);
        }
    }

    private static async Task DispatchChatMessageAsync(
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
            using PacketScope<ChatMessage> lease = PacketFactory<ChatMessage>.Acquire();
            ChatMessage pkt = lease.Value;
            pkt.Channel = channel;
            pkt.SenderId = senderId;
            pkt.SenderName = senderName ?? string.Empty;
            pkt.Text = text ?? string.Empty;
            pkt.ServerTick = serverTick;
            pkt.IsOutgoing = isOutgoing;
            await sender.BroadcastAsync(targets, pkt, nameof(ChatMessage)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(ChatMessage), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }

    private static async Task DispatchSystemNoticeAsync(
        List<IConnection> targets,
        SystemNoticeKind kind,
        string[] args,
        uint noticeId,
        ulong serverTick,
        StreamSender sender)
    {
        try
        {
            using PacketScope<SystemNotice> lease = PacketFactory<SystemNotice>.Acquire();
            SystemNotice pkt = lease.Value;
            pkt.Kind = kind;
            pkt.Args = args ?? [];
            pkt.NoticeId = noticeId;
            pkt.ServerTick = serverTick;
            await sender.BroadcastAsync(targets, pkt, nameof(SystemNotice)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(SystemNotice), ex);
        }
        finally
        {
            StreamSender.Release(targets);
        }
    }
}
