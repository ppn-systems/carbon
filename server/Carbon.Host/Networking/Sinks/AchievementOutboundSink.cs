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
    public void SendAchievementStatus(ulong connectionId, bool isReply, AchievementResult result, string titleId, uint[] counters, string[] earnedIds)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchAchievementStatusAsync(conn, isReply, result, titleId, counters, earnedIds, _sender);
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

    private static async Task DispatchAchievementStatusAsync(
        IConnection connection, bool isReply, AchievementResult result, string titleId, uint[] counters, string[] earnedIds, StreamSender sender)
    {
        try
        {
            using PacketScope<AchievementStatus> lease = PacketFactory<AchievementStatus>.Acquire();
            AchievementStatus pkt = lease.Value;
            pkt.IsReply = isReply;
            pkt.Result = result;
            pkt.TitleId = titleId;
            pkt.Counters = counters;
            pkt.EarnedIds = earnedIds;
            await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(AchievementStatus), ex);
        }
    }

    private static async Task DispatchPlayerTitlesAsync(List<IConnection> targets, bool replace, string[] names, string[] titleIds, StreamSender sender)
    {
        try
        {
            using PacketScope<PlayerTitleSync> lease = PacketFactory<PlayerTitleSync>.Acquire();
            lease.Value.Replace = replace;
            lease.Value.Names = names;
            lease.Value.TitleIds = titleIds;
            await sender.BroadcastAsync(targets, lease.Value, nameof(PlayerTitleSync)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(PlayerTitleSync), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }
}
