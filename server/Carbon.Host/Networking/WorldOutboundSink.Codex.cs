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
        ulong unlockedTitleMask,
        ushort newlyUnlockedTitleId)
    {
        if (this.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchCodexProgressAsync(conn, kind, targetId, newCount, unlockedTitleMask, newlyUnlockedTitleId, _logger);
        }
    }

    private static async Task DispatchCodexStatusAsync(IConnection connection, WorldCodexOutcome snapshot, ILogger logger)
    {
        try
        {
            using PacketScope<CodexStatusSync> lease = PacketFactory<CodexStatusSync>.Acquire();
            CodexStatusSync pkt = lease.Value;
            pkt.Status = snapshot.Status;
            pkt.DiscoveredBiomeMask = snapshot.DiscoveredBiomeMask;
            pkt.UnlockedTitleMask = snapshot.UnlockedTitleMask;
            pkt.CosmeticHeadId = snapshot.CosmeticHeadId;
            pkt.CosmeticChestId = snapshot.CosmeticChestId;
            pkt.CosmeticLegsId = snapshot.CosmeticLegsId;
            pkt.CosmeticFeetId = snapshot.CosmeticFeetId;
            pkt.EquippedTitleId = snapshot.EquippedTitleId;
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
        ulong unlockedTitleMask,
        ushort newlyUnlockedTitleId,
        ILogger logger)
    {
        try
        {
            using PacketScope<CodexProgressSync> lease = PacketFactory<CodexProgressSync>.Acquire();
            CodexProgressSync pkt = lease.Value;
            pkt.Kind = kind;
            pkt.TargetId = targetId;
            pkt.NewCount = newCount;
            pkt.UnlockedTitleMask = unlockedTitleMask;
            pkt.NewlyUnlockedTitleId = newlyUnlockedTitleId;

            await SendStreamAsync(connection, pkt).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogSendFailure(logger, nameof(CodexProgressSync), ex);
        }
    }
}
