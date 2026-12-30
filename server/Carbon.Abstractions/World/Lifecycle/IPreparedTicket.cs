// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.World.Lifecycle;

/// <summary>A request that is finished in the world that prepared it, wherever its sender is by then.</summary>
/// <typeparam name="TTicket">The ticket itself.</typeparam>
public interface IPreparedTicket<TTicket>
    where TTicket : class, IPreparedTicket<TTicket>
{
    /// <summary>Gets the sender's connection.</summary>
    ulong ConnectionId { get; }

    /// <summary>Gets or sets the world that prepared the step.</summary>
    IPreparedStepWorld<TTicket>? Origin { get; set; }

    /// <summary>Gets or sets what the world holds for this ticket; none when nothing was taken or is to come.</summary>
    HeldStep? Held { get; set; }

    /// <summary>Gets or sets the save that has to finish before the step is prepared again.</summary>
    Task? SaveFirst { get; set; }
}
