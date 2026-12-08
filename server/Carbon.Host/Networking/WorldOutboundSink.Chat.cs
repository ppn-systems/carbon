// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Host.Networking;

// Chat (ADR-058): one pooled ChatMessage or SystemNotice per send, shared by every recipient of that send.
internal sealed partial class WorldOutboundSink
{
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
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchChatMessageAsync(targets!, channel, senderId, senderName, text, serverTick, isOutgoing, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendSystemNotice(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchSystemNoticeAsync(targets!, kind, args, noticeId, serverTick, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendChatSettings(ulong connectionId, ushort worldFeeDiamonds)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchChatSettingsAsync(conn, worldFeeDiamonds, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendBlockedList(ulong connectionId, string[] names)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchBlockedListAsync(conn, names, _logger);
        }
    }

    private static async Task DispatchBlockedListAsync(IConnection connection, string[] names, ILogger logger)
    {
        try
        {
            using PacketScope<BlockedList> lease = PacketFactory<BlockedList>.Acquire();
            lease.Value.Names = names ?? [];
            await SendStreamAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(BlockedList), ex);
        }
    }

    private static async Task DispatchChatSettingsAsync(IConnection connection, ushort worldFeeDiamonds, ILogger logger)
    {
        try
        {
            using PacketScope<ChatSettings> lease = PacketFactory<ChatSettings>.Acquire();
            lease.Value.WorldFeeDiamonds = worldFeeDiamonds;
            await SendStreamAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(ChatSettings), ex);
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
        ILogger logger)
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
            await BroadcastToTargetsAsync(targets, pkt, nameof(ChatMessage), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(ChatMessage), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }

    private static async Task DispatchSystemNoticeAsync(
        List<IConnection> targets,
        SystemNoticeKind kind,
        string[] args,
        uint noticeId,
        ulong serverTick,
        ILogger logger)
    {
        try
        {
            using PacketScope<SystemNotice> lease = PacketFactory<SystemNotice>.Acquire();
            SystemNotice pkt = lease.Value;
            pkt.Kind = kind;
            pkt.Args = args ?? [];
            pkt.NoticeId = noticeId;
            pkt.ServerTick = serverTick;
            await BroadcastToTargetsAsync(targets, pkt, nameof(SystemNotice), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(SystemNotice), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }
}
