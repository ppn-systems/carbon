// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Codex;
using Carbon.Abstractions.World.Sinks;
using Carbon.Contracts.Adventures.Codex;
using Carbon.Contracts.Adventures.Codex.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;

namespace Carbon.Host.Networking.Sinks;

/// <summary>What a player has discovered.</summary>
internal sealed class CodexOutboundSink : ICodexOutboundSink
{
    private readonly StreamSender _sender;

    public CodexOutboundSink(StreamSender sender) => _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    /// <inheritdoc/>
    public void SendCodexStatus(ulong connectionId, in WorldCodexOutcome snapshot)
    {
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchCodexStatusAsync(conn, snapshot, _sender);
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
        if (_sender.TryResolveConnection(connectionId, out IConnection? conn) && conn is not null)
        {
            _ = DispatchCodexProgressAsync(conn, kind, targetId, newCount, unlockedDropItemIds, _sender);
        }
    }

    private static async Task DispatchCodexStatusAsync(IConnection connection, WorldCodexOutcome snapshot, StreamSender sender)
    {
        try
        {
            using PacketScope<CodexChangedEvent> lease = PacketFactory<CodexChangedEvent>.Acquire();
            CodexChangedEvent pkt = lease.Value;
            pkt.DiscoveredBiomeMask = snapshot.DiscoveredBiomeMask;
            pkt.MonsterArchetypeIds = snapshot.MonsterArchetypeIds;
            pkt.MonsterKillCounts = snapshot.MonsterKillCounts;
            pkt.DiscoveredItemIds = snapshot.DiscoveredItemIds;
            pkt.DropOwnerArchetypeIds = snapshot.DropOwnerArchetypeIds;
            pkt.DropItemIds = snapshot.DropItemIds;

            try
            {
                await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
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
            sender.Report(nameof(CodexChangedEvent), ex);
        }
    }

    private static async Task DispatchCodexProgressAsync(
        IConnection connection,
        CodexProgressKind kind,
        ushort targetId,
        uint newCount,
        ushort[] unlockedDropItemIds,
        StreamSender sender)
    {
        try
        {
            using PacketScope<CodexProgressedEvent> lease = PacketFactory<CodexProgressedEvent>.Acquire();
            CodexProgressedEvent pkt = lease.Value;
            pkt.Kind = kind;
            pkt.TargetId = targetId;
            pkt.NewCount = newCount;
            pkt.UnlockedDropItemIds = unlockedDropItemIds ?? [];

            try
            {
                await StreamSender.WriteAsync(connection, pkt).ConfigureAwait(false);
            }
            finally
            {
                pkt.UnlockedDropItemIds = [];
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(CodexProgressedEvent), ex);
        }
    }
}
