// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Common;

namespace Carbon.Abstractions.World.Activities;

/// <summary>
/// Outcome of one <see cref="IWorldLuckyWheelService.SubmitLuckyWheelSpinAsync"/> submission (ADR-082).
/// </summary>
/// <param name="Status"><see cref="OpStatus.Ok"/> when the spin ran; otherwise the refusal status.</param>
/// <param name="Error">Specific Lucky Wheel refusal reason (<see cref="LuckyWheelError.None"/> on success).</param>
/// <param name="SpinCount">Number of spins executed (<c>0</c> on refusal).</param>
/// <param name="WedgeIndices">Zero-based wedge indices rolled on the server (<see cref="ReadOnlyMemory{T}.Empty"/> on refusal).</param>
public readonly record struct LuckyWheelSpinReceipt(
    OpStatus Status,
    LuckyWheelError Error,
    byte SpinCount,
    ReadOnlyMemory<byte> WedgeIndices)
{
    /// <summary>Gets whether the spin succeeded and rewards were awarded.</summary>
    public bool IsOk => this.Status == OpStatus.Ok && this.Error == LuckyWheelError.None;

    /// <summary>Creates a refused receipt with zero spins and no rolled wedges.</summary>
    public static LuckyWheelSpinReceipt Refused(OpStatus status, LuckyWheelError error) =>
        new(status, error, 0, ReadOnlyMemory<byte>.Empty);
}
