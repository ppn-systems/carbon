// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Achievements;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Host.Networking;

// Achievements and titles (ADR-108).
internal sealed partial class WorldOutboundSink : IAchievementOutboundSink
{
    /// <inheritdoc/>
    public void SendAchievementStatus(ulong connectionId, bool isReply, AchievementResult result, string titleId, uint[] counters, string[] earnedIds)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchAchievementStatusAsync(conn, isReply, result, titleId, counters, earnedIds, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendPlayerTitles(ReadOnlySpan<ulong> connectionIds, bool replace, string[] names, string[] titleIds)
    {
        List<IConnection> targets = ListPool<IConnection>.Instance.Rent(connectionIds.Length);
        for (int i = 0; i < connectionIds.Length; i++)
        {
            if (this.TryResolveConnection(connectionIds[i], out IConnection? conn) && conn is not null)
            {
                targets.Add(conn);
            }
        }

        _ = DispatchPlayerTitlesAsync(targets, replace, names, titleIds, _logger);
    }

    private static async Task DispatchAchievementStatusAsync(
        IConnection connection, bool isReply, AchievementResult result, string titleId, uint[] counters, string[] earnedIds, ILogger logger)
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
            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(AchievementStatus), ex);
        }
    }

    private static async Task DispatchPlayerTitlesAsync(List<IConnection> targets, bool replace, string[] names, string[] titleIds, ILogger logger)
    {
        try
        {
            using PacketScope<PlayerTitleSync> lease = PacketFactory<PlayerTitleSync>.Acquire();
            lease.Value.Replace = replace;
            lease.Value.Names = names;
            lease.Value.TitleIds = titleIds;
            await BroadcastToTargetsAsync(targets, lease.Value, nameof(PlayerTitleSync), logger).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(PlayerTitleSync), ex);
        }
        finally
        {
            ListPool<IConnection>.Instance.Return(targets);
        }
    }
}
