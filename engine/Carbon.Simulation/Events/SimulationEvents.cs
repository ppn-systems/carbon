// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;

namespace Carbon.Simulation.Events;

/// <summary>
/// The event buffers of one world, one per event type: what systems publish during a tick and consumers read after it.
/// </summary>
public sealed class SimulationEvents
{
    private static int s_nextTypeId;

    private ISimulationEventBuffer?[] _buffers = new ISimulationEventBuffer?[8];

    private static class TypeId<T> where T : unmanaged
    {
        public static readonly int Id = Interlocked.Increment(ref s_nextTypeId) - 1;
    }

    /// <summary>Appends an event to the buffer of its type.</summary>
    /// <typeparam name="T">Unmanaged event struct type.</typeparam>
    /// <param name="simulationEvent">Event payload to publish.</param>
    public void Publish<T>(in T simulationEvent) where T : unmanaged => this.BufferOf<T>().Publish(in simulationEvent);

    /// <summary>Reads all buffered events of type <typeparamref name="T"/> emitted since the last clear.</summary>
    /// <typeparam name="T">Unmanaged event struct type.</typeparam>
    /// <returns>Contiguous read-only span of events.</returns>
    public ReadOnlySpan<T> Read<T>() where T : unmanaged => this.BufferOf<T>().ReadAll();

    /// <summary>Clears all buffered events of type <typeparamref name="T"/>.</summary>
    /// <typeparam name="T">Unmanaged event struct type.</typeparam>
    public void Clear<T>() where T : unmanaged => this.BufferOf<T>().Clear();

    /// <summary>Clears the buffers of every event type.</summary>
    public void ClearAll()
    {
        for (int i = 0; i < _buffers.Length; i++)
        {
            _buffers[i]?.Clear();
        }
    }

    private SimulationEventBuffer<T> BufferOf<T>() where T : unmanaged
    {
        int typeId = TypeId<T>.Id;
        if (typeId >= _buffers.Length)
        {
            int nextSize = _buffers.Length;
            while (nextSize <= typeId)
            {
                nextSize *= 2;
            }

            Array.Resize(ref _buffers, nextSize);
        }

        if (_buffers[typeId] is not SimulationEventBuffer<T> buffer)
        {
            buffer = new SimulationEventBuffer<T>();
            _buffers[typeId] = buffer;
        }

        return buffer;
    }
}
