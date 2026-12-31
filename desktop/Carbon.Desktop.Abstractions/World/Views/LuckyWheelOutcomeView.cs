// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Adventures.LuckyWheel;
using Carbon.Contracts.Common;

namespace Carbon.Desktop.Abstractions.World.Views;

/// <summary>
/// Read-only view of the most recent <see cref="Carbon.Contracts.Adventures.LuckyWheel.S2C.SpinLuckyWheelReply"/> received from the server (ADR-082).
/// </summary>
/// <param name="Status">Server operation status.</param>
/// <param name="Error">Detailed refusal reason (<see cref="LuckyWheelError.None"/> on success).</param>
/// <param name="SpinCount">Number of spins executed (<c>1</c> or <c>10</c>; <c>0</c> on refusal).</param>
/// <param name="WedgeIndices">Zero-based wedge indices rolled on the server.</param>
public readonly record struct LuckyWheelOutcomeView(
    OpStatus Status,
    LuckyWheelError Error,
    byte SpinCount,
    byte[]? WedgeIndices)
{
    /// <summary>Gets whether the spin succeeded and returned at least one rolled wedge.</summary>
    public bool Succeeded => this.Status == OpStatus.Ok && this.Error == LuckyWheelError.None && this.SpinCount > 0;

    /// <summary>Gets the rolled wedge indices as a span.</summary>
    public ReadOnlySpan<byte> Wedges => this.WedgeIndices is { Length: > 0 } arr ? arr : ReadOnlySpan<byte>.Empty;
}
