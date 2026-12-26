// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;

namespace Carbon.Application.World.Rift;

/// <summary>What an offer comes to.</summary>
internal enum RiftDecision : byte
{
    /// <summary>Somebody can still answer.</summary>
    Wait = 0,

    /// <summary>Those who agreed set out.</summary>
    Start = 1,

    /// <summary>No run comes of it.</summary>
    Over = 2,
}

/// <summary>What an offer comes to, and why it is over.</summary>
/// <param name="Decision">Wait, start or over.</param>
/// <param name="Reason">Why it is over; <see cref="RiftEndReason.None"/> otherwise.</param>
internal readonly record struct RiftVerdict(RiftDecision Decision, RiftEndReason Reason = RiftEndReason.None);
