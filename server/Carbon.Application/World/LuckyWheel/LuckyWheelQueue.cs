// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Activities;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.LuckyWheel;

/// <summary>The spins of one world waiting for the tick (ADR-082), limited per connection.</summary>
internal sealed class LuckyWheelQueue(LuckyWheelSpin spin) : IClosesWithWorld, IWorldLuckyWheelService
{
    private readonly AnsweredQueue<Request, LuckyWheelSpinReceipt> _spins = new(new ConnectionWaitingLimit<Request, LuckyWheelSpinReceipt>(
        static request => request.ConnectionId, LuckyWheelSpinReceipt.Refused(OpStatus.RateLimited, LuckyWheelError.InvalidRequest)));

    private readonly Func<Request, LuckyWheelSpinReceipt> _run =
        request => spin.SpinLocked(request.ConnectionId, request.NpcNetworkId, request.SpinCount);

    /// <summary>Queues a spin for the next tick, or refuses it at once when the connection has too many waiting.</summary>
    public ValueTask<LuckyWheelSpinReceipt> SubmitLuckyWheelSpinAsync(ulong connectionId, ulong npcNetworkId, byte spinCount) =>
        _spins.SubmitAsync(new Request(connectionId, npcNetworkId, spinCount));

    /// <summary>Spins what was waiting when the tick started. Called by the tick under the world lock.</summary>
    public void DrainLocked() => _spins.Drain(_run);

    /// <summary>Answers every spin, waiting or later, without running it (shutdown).</summary>
    public void FailPending() => _spins.Close(LuckyWheelSpinReceipt.Refused(OpStatus.Conflict, LuckyWheelError.InvalidRequest));

    /// <inheritdoc/>
    public void CloseLocked()
    {
    }

    private readonly record struct Request(ulong ConnectionId, ulong NpcNetworkId, byte SpinCount);
}
