// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using Carbon.Abstractions.Permissions;

namespace Carbon.Abstractions.Commands;

/// <summary>Runs the orders given over the network to their end, one per connection at a time (ADR-137).</summary>
public interface ICommandOrders
{
    /// <summary>
    /// Begins <paramref name="rawCommand"/> on the calling thread and returns the task that ends once the answer is sent.
    /// The task never fails.
    /// </summary>
    Task RunAsync(CommandCaller caller, ushort sequenceId, string rawCommand);
}
