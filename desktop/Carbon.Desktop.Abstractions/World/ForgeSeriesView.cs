// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Enhancement;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>What the last series of forge attempts did and cost, as the server said it (ADR-197).</summary>
/// <param name="ItemId">The item worked on.</param>
/// <param name="Attempts">Attempts made.</param>
/// <param name="PreviousLevel">Level before the series.</param>
/// <param name="NewLevel">Level after it (0 when the item broke).</param>
/// <param name="Stop">Why it ended.</param>
/// <param name="LastOutcome">The outcome of the last attempt.</param>
/// <param name="ProtectionConsumed">Whether the last attempt spent a protection scroll.</param>
/// <param name="ProtectionItemId">The scroll that was asked for, or 0.</param>
/// <param name="GoldSpent">Gold paid.</param>
/// <param name="ScrollsSpent">Protection scrolls spent.</param>
/// <param name="MaterialIds">Item ids of the materials spent.</param>
/// <param name="MaterialCounts">How many of each was spent.</param>
public sealed record ForgeSeriesView(
    ushort ItemId,
    int Attempts,
    byte PreviousLevel,
    byte NewLevel,
    SeriesStop Stop,
    EnhancementOutcome LastOutcome,
    bool ProtectionConsumed,
    ushort ProtectionItemId,
    long GoldSpent,
    int ScrollsSpent,
    ushort[] MaterialIds,
    ushort[] MaterialCounts)
{
    /// <summary>Gets the view of no series.</summary>
    public static ForgeSeriesView None { get; } =
        new(0, 0, 0, 0, SeriesStop.None, EnhancementOutcome.None, false, 0, 0L, 0, [], []);

    /// <summary>Gets what the series as a whole did to the item.</summary>
    public EnhancementOutcome Net => this.Stop == SeriesStop.None
        ? EnhancementOutcome.None
        : ForgeSeries.NetOutcome(this.Stop, this.PreviousLevel, this.NewLevel);
}
