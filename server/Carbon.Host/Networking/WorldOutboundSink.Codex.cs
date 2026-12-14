// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Codex;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.S2C;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking;

internal sealed partial class WorldOutboundSink
{
    /// <inheritdoc/>
    public void SendCodexStatus(ulong connectionId, in WorldCodexOutcome snapshot)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchCodexStatusAsync(conn, snapshot, _logger);
        }
    }

    /// <inheritdoc/>
    public void SendCodexProgress(
        ulong connectionId,
        CodexProgressKind kind,
        ushort targetId,
        uint newCount,
        ushort[] unlockedDropItemIds)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchCodexProgressAsync(conn, kind, targetId, newCount, unlockedDropItemIds, _logger);
        }
    }

    private static async Task DispatchCodexStatusAsync(IConnection connection, WorldCodexOutcome snapshot, ILogger logger)
    {
        try
        {
            using PacketScope<CodexStatusSync> lease = PacketFactory<CodexStatusSync>.Acquire();
            CodexStatusSync pkt = lease.Value;
            pkt.DiscoveredBiomeMask = snapshot.DiscoveredBiomeMask;
            pkt.MonsterArchetypeIds = snapshot.MonsterArchetypeIds;
            pkt.MonsterKillCounts = snapshot.MonsterKillCounts;
            pkt.DiscoveredItemIds = snapshot.DiscoveredItemIds;
            pkt.DropOwnerArchetypeIds = snapshot.DropOwnerArchetypeIds;
            pkt.DropItemIds = snapshot.DropItemIds;

            try
            {
                await SendStreamAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                pkt.MonsterArchetypeIds = [];
                pkt.MonsterKillCounts = [];
                pkt.DiscoveredItemIds = [];
                pkt.DropOwnerArchetypeIds = [];
                pkt.DropItemIds = [];
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(CodexStatusSync), ex);
        }
    }

    private static async Task DispatchCodexProgressAsync(
        IConnection connection,
        CodexProgressKind kind,
        ushort targetId,
        uint newCount,
        ushort[] unlockedDropItemIds,
        ILogger logger)
    {
        try
        {
            using PacketScope<CodexProgressSync> lease = PacketFactory<CodexProgressSync>.Acquire();
            CodexProgressSync pkt = lease.Value;
            pkt.Kind = kind;
            pkt.TargetId = targetId;
            pkt.NewCount = newCount;
            pkt.UnlockedDropItemIds = unlockedDropItemIds ?? [];

            try
            {
                await SendStreamAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                pkt.UnlockedDropItemIds = [];
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(CodexProgressSync), ex);
        }
    }
}
