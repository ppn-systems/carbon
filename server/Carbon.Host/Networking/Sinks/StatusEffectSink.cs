// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Host.Networking.Columns;
using Nalix.Abstractions.Networking;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Host.Networking.Sinks;

/// <summary>The status effects of a player (ADR-029).</summary>
internal sealed class StatusEffectSink : IStatusEffectSink
{
    private readonly StreamSender _sender;
    private readonly TypedObjectPool<StatusEffectColumns> _statusEffectColumns;

    public StatusEffectSink(StreamSender sender)
    {
        _sender = sender ?? throw new ArgumentNullException(nameof(sender));
        _statusEffectColumns = ObjectPool.Default.CreateTypedPool<StatusEffectColumns>();
    }

    /// <inheritdoc/>
    public void SendStatusEffects(ulong connectionId, ReadOnlySpan<StatusEffectEntry> entries)
    {
        if (!_sender.TryResolveConnection(connectionId, out IConnection? conn) || conn is null)
        {
            return;
        }

        StatusEffectColumns columns;
        if (entries.Length == 0)
        {
            columns = StatusEffectColumns.Empty;
        }
        else
        {
            columns = _statusEffectColumns.Get();
            columns.CopyFrom(entries);
        }

        _ = DispatchStatusEffectsAsync(conn, columns, _statusEffectColumns, _sender);
    }

    /// <summary>Copies the owner's effect list (ADR-029 D9, with levels per ADR-036 D4) into the packet's parallel columns.</summary>
    internal static void PopulateStatusEffectsChangedEvent(StatusEffectsChangedEvent pkt, ReadOnlySpan<StatusEffectEntry> entries)
    {
        if (entries.Length == 0)
        {
            PopulateStatusEffectsChangedEvent(pkt, StatusEffectColumns.Empty);
            return;
        }

        StatusEffectColumns columns = new();
        columns.CopyFrom(entries);
        PopulateStatusEffectsChangedEvent(pkt, columns);
    }

    /// <summary>Assigns pre-populated <paramref name="columns"/> to the packet's parallel columns.</summary>
    internal static void PopulateStatusEffectsChangedEvent(StatusEffectsChangedEvent pkt, StatusEffectColumns columns)
    {
        pkt.EffectIds = columns.EffectIds;
        pkt.Stacks = columns.Stacks;
        pkt.RemainingMs = columns.RemainingMs;
        pkt.DurationMs = columns.DurationMs;
        pkt.Magnitudes = columns.Magnitudes;
        pkt.SourceKinds = columns.SourceKinds;
        pkt.SourceIds = columns.SourceIds;
        pkt.Levels = columns.Levels;
    }

    internal static void ClearStatusEffectColumns(StatusEffectsChangedEvent pkt)
    {
        pkt.EffectIds = ReadOnlyMemory<ushort>.Empty;
        pkt.Stacks = ReadOnlyMemory<byte>.Empty;
        pkt.RemainingMs = ReadOnlyMemory<uint>.Empty;
        pkt.DurationMs = ReadOnlyMemory<uint>.Empty;
        pkt.Magnitudes = ReadOnlyMemory<float>.Empty;
        pkt.SourceKinds = ReadOnlyMemory<byte>.Empty;
        pkt.SourceIds = ReadOnlyMemory<ushort>.Empty;
        pkt.Levels = ReadOnlyMemory<byte>.Empty;
    }

    private static async Task DispatchStatusEffectsAsync(
        IConnection connection,
        StatusEffectColumns columns,
        TypedObjectPool<StatusEffectColumns> pool,
        StreamSender sender)
    {
        try
        {
            using PacketScope<StatusEffectsChangedEvent> lease = PacketFactory<StatusEffectsChangedEvent>.Acquire();
            PopulateStatusEffectsChangedEvent(lease.Value, columns);
            try
            {
                await StreamSender.WriteAsync(connection, lease.Value).ConfigureAwait(false);
            }
            finally
            {
                ClearStatusEffectColumns(lease.Value);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            sender.Report(nameof(StatusEffectsChangedEvent), ex);
        }
        finally
        {
            if (!ReferenceEquals(columns, StatusEffectColumns.Empty))
            {
                pool.Return(columns);
            }
        }
    }
}
