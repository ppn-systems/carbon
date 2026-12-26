// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.World.Sinks;

namespace Carbon.Application.World.Replication.Sending;

/// <summary>Values that messages of another kind slice: nothing to send, emptied with the batch.</summary>
internal sealed class CarriedColumn<T>(List<T> values) : IOutboundColumn
{
    public void Send(OutboundBatch batch, WorldSinks sinks)
    {
    }

    public void Clear() => values.Clear();
}
