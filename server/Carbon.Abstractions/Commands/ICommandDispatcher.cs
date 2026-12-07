// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Permissions;

namespace Carbon.Abstractions.Commands;

/// <summary>
/// Central dispatcher executing authorized slash commands from in-game players or the dedicated console (ADR-065).
/// </summary>
public interface ICommandDispatcher
{
    /// <summary>Gets all registered command descriptors in registration order.</summary>
    string[] BuildCommandTree(CommandCaller caller);

    /// <summary>Parses, authorizes, rate-limits, logs, and executes <paramref name="rawCommand"/>.</summary>
    Task<CommandOutcome> ExecuteAsync(CommandCaller caller, string rawCommand, CancellationToken ct = default);

    /// <summary>Removes transient rate-limit state associated with a disconnected <paramref name="connectionId"/>.</summary>
    void ClearConnection(ulong connectionId);
}
