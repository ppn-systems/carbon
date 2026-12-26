// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Abstractions.World.Sinks;

namespace Carbon.Application.World.Replication.Sending;

/// <summary>The messages of one kind that a tick staged, and the one description of how they are sent.</summary>
internal sealed class OutboundKind<T>(int capacity, OutboundSend<T> send) : IReadOnlyList<T>, IOutboundColumn
{
    private readonly List<T> _messages = new(capacity);

    public int Count => _messages.Count;

    public T this[int index] => _messages[index];

    public void Add(T message) => _messages.Add(message);

    public void Clear() => _messages.Clear();

    public void Send(OutboundBatch batch, WorldSinks sinks)
    {
        // A sink stages nothing into the batch that is being sent, so the span stays as long as the walk.
        System.Span<T> messages = CollectionsMarshal.AsSpan(_messages);
        for (int i = 0; i < messages.Length; i++)
        {
            send(in messages[i], batch, sinks);
        }
    }

    public List<T>.Enumerator GetEnumerator() => _messages.GetEnumerator();

    IEnumerator<T> IEnumerable<T>.GetEnumerator() => this.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}
