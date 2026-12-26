// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World;

/// <summary>A request that is finished in the world that prepared it, wherever its sender is by then.</summary>
/// <typeparam name="TTicket">The ticket itself.</typeparam>
public interface IPreparedTicket<TTicket>
    where TTicket : class, IPreparedTicket<TTicket>
{
    /// <summary>Gets the sender's connection.</summary>
    ulong ConnectionId { get; }

    /// <summary>Gets or sets the world that prepared the step.</summary>
    IPreparedStepWorld<TTicket>? Origin { get; set; }
}
