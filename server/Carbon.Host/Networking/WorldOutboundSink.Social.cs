// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Contracts.Social.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Host.Networking;

// Friends and guilds (ADR-060): one pooled packet per send, shared by every recipient of that send.
internal sealed partial class WorldOutboundSink : ISocialOutboundSink
{
    /// <inheritdoc/>
    public void SendFriendList(ulong connectionId, string[] names, byte[] online)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchFriendListAsync(conn, names, online, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendFriendPresence(ReadOnlySpan<ulong> recipientConnectionIds, string name, bool online)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchFriendPresenceAsync(targets!, name, online, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendGuildInfo(ulong connectionId, GuildInfoView info)
    {
        ArgumentNullException.ThrowIfNull(info);
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchGuildInfoAsync(conn, info, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendGuildTags(ReadOnlySpan<ulong> recipientConnectionIds, bool replace, string[] names, string[] tags)
    {
        if (this.TryCollectStreamTargets(recipientConnectionIds, out List<IConnection>? targets))
        {
            _ = DispatchGuildTagsAsync(targets!, replace, names, tags, _logger);
        }
    }

    private static async Task DispatchFriendListAsync(IConnection connection, string[] names, byte[] online, ILogger logger)
    {
        try
        {
            using PacketScope<FriendList> lease = PacketFactory<FriendList>.Acquire();
            lease.Value.Names = names ?? [];
            lease.Value.Online = online ?? [];
            await SendStreamAsync(connection, lease.Value).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(FriendList), ex);
        }
    }

    private static async Task DispatchFriendPresenceAsync(List<IConnection> targets, string name, bool online, ILogger logger)
    {
        try
        {
            using PacketScope<FriendPresence> lease = PacketFactory<FriendPresence>.Acquire();
            lease.Value.Name = name ?? string.Empty;
            lease.Value.Online = online;
            await BroadcastToTargetsAsync(targets, lease.Value, nameof(FriendPresence), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(FriendPresence), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }

    private static async Task DispatchGuildInfoAsync(IConnection connection, GuildInfoView info, ILogger logger)
    {
        try
        {
            using PacketScope<GuildInfo> lease = PacketFactory<GuildInfo>.Acquire();
            GuildInfo pkt = lease.Value;
            pkt.Name = info.Name;
            pkt.Tag = info.Tag;
            pkt.MyRank = info.MyRank;
            pkt.MemberNames = info.MemberNames;
            pkt.MemberRanks = info.MemberRanks;
            pkt.MemberOnline = info.MemberOnline;
            pkt.CreateCostGold = info.CreateCostGold;
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(GuildInfo), ex);
        }
    }

    private static async Task DispatchGuildTagsAsync(List<IConnection> targets, bool replace, string[] names, string[] tags, ILogger logger)
    {
        try
        {
            using PacketScope<GuildTagSync> lease = PacketFactory<GuildTagSync>.Acquire();
            lease.Value.Replace = replace;
            lease.Value.Names = names ?? [];
            lease.Value.Tags = tags ?? [];
            await BroadcastToTargetsAsync(targets, lease.Value, nameof(GuildTagSync), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(GuildTagSync), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }
}
