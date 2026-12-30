// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Building;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.Chunks.C2S;
using Carbon.Contracts.Maps.Chunks.S2C;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Maps.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;
using Nalix.Framework.Memory.Objects;
using Nalix.Framework.Memory.Pools;

namespace Carbon.Handlers.World.Environment;

/// <summary>Streams the changes of a chunk, and the plots that stand on it.</summary>
[PacketHandler("Carbon.Chunk")]
public sealed class ChunkHandlers
{
    private readonly IConnectionPort<IWorldChunkService> _chunks;
    private readonly IConnectionPort<IWorldFarmingService> _farming;
    private readonly ISessionTransportRegistry _transports;
    private readonly TypedObjectPool<ChunkDeltaColumns> _columns = ObjectPool.Default.CreateTypedPool<ChunkDeltaColumns>();

    /// <summary>Initializes a new instance of the <see cref="ChunkHandlers"/> class.</summary>
    public ChunkHandlers(IConnectionPort<IWorldChunkService> chunks, IConnectionPort<IWorldFarmingService> farming, ISessionTransportRegistry transports)
    {
        _chunks = chunks ?? throw new ArgumentNullException(nameof(chunks));
        _farming = farming ?? throw new ArgumentNullException(nameof(farming));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
    }

    /// <summary>Opcode <c>0x3000</c>. Streams chunk delta state when newer than the client's cached revision.</summary>
    [PacketOpcode(MapOpCode.FetchMapChunk)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(120, 120)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleFetchMapChunkAsync(IPacketContext<FetchMapChunk> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while it is suspended (audit TS-4).
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        FetchMapChunk req = context.Packet;
        ulong connectionId = _transports.ResolveLogicalConnectionId(context.Connection);
        int chunkX = req.ChunkX;
        int chunkY = req.ChunkY;
        uint knownRevision = req.KnownRevision;

        ChunkDeltaColumns columns = _columns.Get();
        try
        {
            using PacketScope<FetchMapChunkReply> lease = PacketFactory<FetchMapChunkReply>.Acquire();
            if (_chunks.Resolve(connectionId).TryPopulateChunkDeltaPacket(connectionId, chunkX, chunkY, knownRevision, lease.Value, isEndOfStream: false, columns))
            {
                try
                {
                    await sender.ReplyAsync(lease.Value, ct).ConfigureAwait(false);
                }
                finally
                {
                    ChunkDeltaColumns.ClearPacket(lease.Value);
                }
            }
        }
        finally
        {
            _columns.Return(columns);
        }

        // ADR-103: the plots of the chunk follow its delta, so a player who arrives later sees the crops.
        for (int start = 0; ; start += FarmPlotsChangedEvent.MaxPlots)
        {
            using PacketScope<FarmPlotsChangedEvent> plots = PacketFactory<FarmPlotsChangedEvent>.Acquire();
            if (!_farming.Resolve(connectionId).TryPopulateFarmPlotSync(connectionId, chunkX, chunkY, start, plots.Value))
            {
                break;
            }

            await sender.SendAsync(plots.Value, ct).ConfigureAwait(false);
        }

        using PacketScope<FetchMapChunkReply> termLease = PacketFactory<FetchMapChunkReply>.Acquire();
        FetchMapChunkReply terminator = termLease.Value;
        terminator.IsEndOfStream = true;
        terminator.IsTerminator = true;
        terminator.ChunkX = chunkX;
        terminator.ChunkY = chunkY;
        await sender.ReplyAsync(terminator, ct).ConfigureAwait(false);
    }
}
