// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Achievements;
using Carbon.Contracts.Adventures.Achievements;
using Carbon.Contracts.Adventures.Achievements.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Host.Networking.Sinks;

/// <summary>Achievements and titles (ADR-108).</summary>
internal sealed class AchievementOutboundSink : IAchievementOutboundSink
{
    private readonly StreamSender _sender;

    public AchievementOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendAchievementsChangedEvent(ulong connectionId, bool isReply, AchievementResult result, string titleId, uint[] counters, string[] earnedIds)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchAchievementsChangedEventAsync(conn, isReply, result, titleId, counters, earnedIds, _sender);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerTitles(ReadOnlySpan<ulong> connectionIds, bool replace, string[] names, string[] titleIds)
    {
        List<IConnection> targets = ListPool<IConnection>.Instance.Rent(connectionIds.Length);
        for (int i = 0; i < connectionIds.Length; i++)
        {
            if (_sender.TryResolveConnection(connectionIds[i], out IConnection? conn) && conn is not null)
            {
                targets.Add(conn);
            }
        }

        _ = DispatchPlayerTitlesAsync(targets, replace, names, titleIds, _sender);
    }

    private static async Task DispatchAchievementsChangedEventAsync(
        IConnection connection, bool isReply, AchievementResult result, string titleId, uint[] counters, string[] earnedIds, StreamSender sender)
    {
        try
        {
            using PacketScope<AchievementsChangedEvent> lease = PacketFactory<AchievementsChangedEvent>.Acquire();
            AchievementsChangedEvent pkt = lease.Value;
            pkt.IsReply = isReply;
            pkt.Result = result;
            pkt.TitleId = titleId;
            pkt.Counters = counters;
            pkt.EarnedIds = earnedIds;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(AchievementsChangedEvent), ex);
        }
    }

    private static async Task DispatchPlayerTitlesAsync(List<IConnection> targets, bool replace, string[] names, string[] titleIds, StreamSender sender)
    {
        try
        {
            using PacketScope<PlayerTitlesChangedEvent> lease = PacketFactory<PlayerTitlesChangedEvent>.Acquire();
            lease.Value.Replace = replace;
            lease.Value.Names = names;
            lease.Value.TitleIds = titleIds;
            await sender.BroadcastAsync(targets, lease.Value, nameof(PlayerTitlesChangedEvent)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PlayerTitlesChangedEvent), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }
}
