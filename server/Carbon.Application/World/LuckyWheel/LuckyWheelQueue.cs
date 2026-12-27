// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Commands;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.LuckyWheel;

/// <summary>The spins of one world waiting for the tick (ADR-082). Submitting never takes the world lock.</summary>
internal sealed class LuckyWheelQueue(LuckyWheelSpin spin) : IWorldLuckyWheelService
{
    private readonly ConcurrentQueue<Pending> _spins = new();
    private readonly WaitingRequests _waiting = new();

    /// <summary>Queues a spin for the next tick, or refuses it at once when the connection has too many waiting.</summary>
    public ValueTask<LuckyWheelSpinReceipt> SubmitLuckyWheelSpinAsync(ulong connectionId, ulong npcNetworkId, byte spinCount)
    {
        if (!_waiting.TryTake(connectionId))
        {
            return ValueTask.FromResult(LuckyWheelSpinReceipt.Refused(OpStatus.RateLimited, LuckyWheelError.InvalidRequest));
        }

        Pending request = new(connectionId, npcNetworkId, spinCount);
        _spins.Enqueue(request);
        return new ValueTask<LuckyWheelSpinReceipt>(request.Completion.Task);
    }

    /// <summary>Spins what was waiting when the tick started. Called by the tick under the world lock.</summary>
    public void DrainLocked()
    {
        int budget = _spins.Count;
        for (int i = 0; i < budget && _spins.TryDequeue(out Pending? pending); i++)
        {
            _waiting.Release(pending.ConnectionId);
            try
            {
                _ = pending.Completion.TrySetResult(spin.SpinLocked(pending.ConnectionId, pending.NpcNetworkId, pending.SpinCount));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _ = pending.Completion.TrySetException(ex);
            }
        }
    }

    /// <summary>Answers every waiting spin without running it (shutdown).</summary>
    public void FailPending()
    {
        while (_spins.TryDequeue(out Pending? pending))
        {
            _waiting.Release(pending.ConnectionId);
            _ = pending.Completion.TrySetResult(LuckyWheelSpinReceipt.Refused(OpStatus.Conflict, LuckyWheelError.InvalidRequest));
        }
    }

    private sealed class Pending(ulong connectionId, ulong npcNetworkId, byte spinCount)
    {
        public ulong ConnectionId { get; } = connectionId;

        public ulong NpcNetworkId { get; } = npcNetworkId;

        public byte SpinCount { get; } = spinCount;

        public TaskCompletionSource<LuckyWheelSpinReceipt> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
