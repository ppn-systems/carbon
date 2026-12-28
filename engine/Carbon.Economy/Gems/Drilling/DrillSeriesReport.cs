// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;

namespace Carbon.Economy.Gems.Drilling;

/// <summary>
/// What a series of attempts at drilling did and cost (ADR-197 D8). <see cref="DrillSeries"/> writes it; whoever asked for
/// the series keeps it, so the series itself hands back no object.
/// </summary>
public sealed class DrillSeriesReport
{
    /// <summary>Gets the item worked on.</summary>
    public uint ItemId { get; private set; }

    /// <summary>Gets the socket the series worked on: the first not drilled when it began.</summary>
    public byte Socket { get; private set; }

    /// <summary>Gets the attempts made; each took one bit.</summary>
    public int Attempts { get; private set; }

    /// <summary>Gets the gold paid.</summary>
    public long GoldSpent { get; private set; }

    /// <summary>Gets why the series ended.</summary>
    public SeriesStop Stop { get; private set; }

    /// <summary>Gets whether the socket opened.</summary>
    public bool Opened => this.Stop == SeriesStop.Reached;

    /// <summary>Forgets the series before.</summary>
    internal void Begin(uint itemId, byte socket)
    {
        this.ItemId = itemId;
        this.Socket = socket;
        this.Attempts = 0;
        this.GoldSpent = 0L;
        this.Stop = SeriesStop.None;
    }

    /// <summary>Adds an attempt that ran.</summary>
    internal void Add(in DrillAttempt attempt)
    {
        this.Attempts++;
        this.GoldSpent += attempt.GoldSpent;
    }

    /// <summary>Closes the series.</summary>
    internal void End(SeriesStop stop) => this.Stop = stop;
}
