// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;

namespace Carbon.Application.Commands;

/// <summary>
/// Per-invocation execution context passed to a registered command callback (ADR-065).
/// </summary>
public sealed class CommandExecutionContext
{
    internal CommandExecutionContext(
        CommandCaller caller,
        string verb,
        string[] args,
        string rawCommand,
        CommandServices services,
        CommandDispatcher dispatcher)
    {
        this.Caller = caller;
        this.Verb = verb;
        this.Args = args;
        this.RawCommand = rawCommand;
        this.Services = services;
        this.Dispatcher = dispatcher;
    }

    /// <summary>Gets the authenticated caller or console issuer.</summary>
    public CommandCaller Caller { get; }

    /// <summary>Gets the matched lowercase command verb or alias.</summary>
    public string Verb { get; }

    /// <summary>Gets the parsed command arguments.</summary>
    public string[] Args { get; }

    /// <summary>Gets the raw unsplit input line for audit logs.</summary>
    public string RawCommand { get; }

    /// <summary>Gets the server services available to command handlers.</summary>
    public CommandServices Services { get; }

    /// <summary>Gets the owning dispatcher (e.g. for <c>/help</c> listing).</summary>
    public CommandDispatcher Dispatcher { get; }

    /// <summary>Resolves the effective player target (argument or caller when not console).</summary>
    public bool TryResolveTargetPlayer(int argIndex, out ulong connectionId, out string name, out bool missingExplicitArg)
    {
        missingExplicitArg = false;
        if (argIndex >= 0 && argIndex < this.Args.Length && !string.IsNullOrWhiteSpace(this.Args[argIndex]))
        {
            string requested = this.Args[argIndex];
            if (this.Services.Roster.TryFindOnlinePlayer(requested, out OnlinePlayerEntry found))
            {
                connectionId = found.ConnectionId;
                name = found.Name;
                return true;
            }

            connectionId = 0UL;
            name = requested;
            return false;
        }

        if (this.Caller.IsConsole)
        {
            missingExplicitArg = true;
            connectionId = 0UL;
            name = string.Empty;
            return false;
        }

        connectionId = this.Caller.ConnectionId;
        name = this.Caller.CharacterName;
        return connectionId != 0UL;
    }
}
