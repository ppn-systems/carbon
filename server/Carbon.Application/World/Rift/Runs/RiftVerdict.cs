// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Rift.Offers;
using Carbon.Contracts.Adventures.Rifts;

namespace Carbon.Application.World.Rift.Runs;

/// <summary>What an offer comes to, and why it is over.</summary>
/// <param name="Decision">Wait, start or over.</param>
/// <param name="Reason">Why it is over; <see cref="RiftEndReason.None"/> otherwise.</param>
internal readonly record struct RiftVerdict(RiftDecision Decision, RiftEndReason Reason = RiftEndReason.None);
