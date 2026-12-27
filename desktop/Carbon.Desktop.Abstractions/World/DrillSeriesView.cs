// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;

namespace Carbon.Desktop.Abstractions.World;

/// <summary>What the last series of attempts at drilling did and cost, as the server said it (ADR-197).</summary>
/// <param name="ItemId">The item worked on.</param>
/// <param name="Socket">The socket the series drilled at.</param>
/// <param name="Attempts">Attempts made; each took one bit.</param>
/// <param name="Stop">Why it ended.</param>
/// <param name="GoldSpent">Gold paid.</param>
public sealed record DrillSeriesView(ushort ItemId, byte Socket, int Attempts, SeriesStop Stop, long GoldSpent)
{
    /// <summary>Gets the view of no series.</summary>
    public static DrillSeriesView None { get; } = new(0, 0, 0, SeriesStop.None, 0L);

    /// <summary>Gets whether the socket opened.</summary>
    public bool Opened => this.Stop == SeriesStop.Reached;
}
