// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Activities;

/// <summary>The lucky wheel of one world (ADR-082).</summary>
public interface IWorldLuckyWheelService
{
    /// <summary>Queues a spin of one or ten turns at the wheel keeper for the next tick.</summary>
    ValueTask<LuckyWheelSpinReceipt> SubmitLuckyWheelSpinAsync(ulong connectionId, ulong npcNetworkId, byte spinCount);
}
