// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks.Combat;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Hosting.Networking.Rows;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Hosting.Networking.Sinks.Combat;

/// <summary>The status effects of a player (ADR-029).</summary>
internal sealed class StatusEffectSink : IStatusEffectSink
{
    private readonly StreamSender _sender;
    private readonly TypedObjectPool<StatusEffectRows> _statusEffectRows;

    public StatusEffectSink(StreamSender sender)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _statusEffectRows = ObjectPool.Default.CreateTypedPool<StatusEffectRows>();
    }

    /// <inheritdoc/>
    public void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries)
    {
        if (!_sender.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        StatusEffectRows rows;
        if (entries.Length == 0)
        {
            rows = StatusEffectRows.Empty;
        }
        else
        {
            rows = _statusEffectRows.Get();
            rows.CopyFrom(entries);
        }

        _ = DispatchStatusEffectsAsync(conn, rows, _statusEffectRows, _sender);
    }

    /// <summary>Copies the owner's effect list (ADR-029 D9, with levels per ADR-036 D4) into the packet's rows.</summary>
    internal static void PopulateStatusEffectsChangedEvent(StatusEffectsChangedEvent pkt, ReadOnlySpan<StatusEffectEntry> entries)
    {
        if (entries.Length == 0)
        {
            PopulateStatusEffectsChangedEvent(pkt, StatusEffectRows.Empty);
            return;
        }

        StatusEffectRows rows = new();
        rows.CopyFrom(entries);
        PopulateStatusEffectsChangedEvent(pkt, rows);
    }

    /// <summary>Assigns pre-populated <paramref name="rows"/> to the packet's rows.</summary>
    internal static void PopulateStatusEffectsChangedEvent(StatusEffectsChangedEvent pkt, StatusEffectRows rows) =>
        pkt.Effects = rows.Rows;

    internal static void ClearStatusEffectRows(StatusEffectsChangedEvent pkt) =>
        pkt.Effects = ReadOnlyMemory<StatusEffectWire>.Empty;

    private static async Task DispatchStatusEffectsAsync(
        IConnection connection,
        StatusEffectRows rows,
        TypedObjectPool<StatusEffectRows> pool,
        StreamSender sender)
    {
        try
        {
            using PacketScope<StatusEffectsChangedEvent> lease = PacketFactory<StatusEffectsChangedEvent>.Acquire();
            PopulateStatusEffectsChangedEvent(lease.Value, rows);
            try
            {
                await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
            }
            finally
            {
                ClearStatusEffectRows(lease.Value);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(StatusEffectsChangedEvent), ex);
        }
        finally
        {
            if (!ReferenceEquals(rows, StatusEffectRows.Empty))
            {
                pool.Return(rows);
            }
        }
    }
}
