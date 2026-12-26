// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Sinks;

namespace Carbon.Application.World.Replication.Sending;

/// <summary>One column of a tick's batch: what <see cref="OutboundBatch"/> walks to send and to empty.</summary>
internal interface IOutboundColumn
{
    /// <summary>Sends what the column holds; a column that only carries values for another sends nothing.</summary>
    void Send(OutboundBatch batch, WorldSinks sinks);

    void Clear();
}
