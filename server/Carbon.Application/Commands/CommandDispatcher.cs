// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Commands.Audit;
using Carbon.Application.Commands.Parsing;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands;

/// <summary>
/// Slim orchestrator coordinating slash-command tokenization, sliding-window rate limiting, RBAC checks,
/// handler invocation, audit logging, and command-tree synchronization (ADR-065).
/// </summary>
public sealed class CommandDispatcher : ICommandDispatcher, ICommandTreeSynchronizer
{
    private readonly CommandRegistry _registry;
    private readonly CommandRateLimiter _rateLimiter;
    private readonly CommandAuditLogger _auditLogger;
    private readonly ICommandTreeSynchronizer _treeSynchronizer;
    private readonly ICommandAuthorization _authorization;

    /// <summary>Initializes a new instance of the <see cref="CommandDispatcher"/> class.</summary>
    public CommandDispatcher(
        CommandRegistry registry,
        CommandRateLimiter rateLimiter,
        CommandAuditLogger auditLogger,
        ICommandTreeSynchronizer treeSynchronizer,
        ICommandAuthorization authorization)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _rateLimiter = rateLimiter ?? throw new ArgumentNullException(nameof(rateLimiter));
        _auditLogger = auditLogger ?? throw new ArgumentNullException(nameof(auditLogger));
        _treeSynchronizer = treeSynchronizer ?? throw new ArgumentNullException(nameof(treeSynchronizer));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
    }

    /// <inheritdoc/>
    public string[] BuildCommandTree(CommandCaller caller) =>
        _treeSynchronizer.BuildCommandTree(caller);

    /// <summary>Pushes filtered <see cref="Contracts.Social.Commands.S2C.CommandTreeChangedEvent"/> to one connection if online.</summary>
    public void SyncCommandTreeToConnection(ulong connectionId, string characterName) =>
        _treeSynchronizer.SyncCommandTreeToConnection(connectionId, characterName);

    /// <summary>Pushes refreshed <see cref="Contracts.Social.Commands.S2C.CommandTreeChangedEvent"/> entries to every active connection.</summary>
    public void BroadcastCommandTrees() =>
        _treeSynchronizer.BroadcastCommandTrees();

    /// <summary>
    /// Atomically replaces mod extension slash commands and pushes updated command trees to online clients (ADR-071).
    /// </summary>
    public void ReplaceExtensionCommands(IReadOnlyList<ISlashCommand> extensions)
    {
        _registry.ReplaceExtensions(extensions);
        _treeSynchronizer.BroadcastCommandTrees();
    }

    /// <inheritdoc/>
    public void ClearConnection(ulong connectionId) =>
        _rateLimiter.ClearConnection(connectionId);

    /// <inheritdoc/>
    public async Task<CommandOutcome> ExecuteAsync(CommandCaller caller, string rawCommand, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(caller);
        TokenizedCommand parsed = CommandTokenizer.Tokenize(rawCommand);
        if (parsed.Status == CommandTokenizeStatus.Empty)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/help");
        }

        if (parsed.Status == CommandTokenizeStatus.TooLong)
        {
            return CommandOutcome.Fail(
                CommandFeedbackCode.InvalidArgument,
                rawCommand.Length.ToString(CultureInfo.InvariantCulture),
                ChatLimits.MaxCommandLength.ToString(CultureInfo.InvariantCulture));
        }

        if (parsed.Status == CommandTokenizeStatus.UnclosedQuote)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "\"...\"");
        }

        if (!caller.IsConsole && !_rateLimiter.TryConsume(caller.ConnectionId))
        {
            _auditLogger.LogResult(caller, rawCommand, CommandFeedbackCode.RateLimited);
            return CommandOutcome.Fail(CommandFeedbackCode.RateLimited);
        }

        if (!_registry.TryGet(parsed.Verb, out ISlashCommand? command))
        {
            _auditLogger.LogResult(caller, rawCommand, CommandFeedbackCode.UnknownCommand);
            return CommandOutcome.Fail(CommandFeedbackCode.UnknownCommand, parsed.Verb);
        }

        if (caller.IsConsole && !command.Descriptor.AllowConsole)
        {
            _auditLogger.LogResult(caller, rawCommand, CommandFeedbackCode.ConsoleRequiresPlayer);
            return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, command.Descriptor.Usage);
        }

        if (!command.Descriptor.IsOpenTo(caller, _authorization))
        {
            _auditLogger.LogResult(caller, rawCommand, CommandFeedbackCode.PermissionDenied);
            return CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, command.Descriptor.Name);
        }

        CommandInvocation invocation = new(caller, parsed.Verb, parsed.Args, rawCommand);
        CommandOutcome outcome;
        try
        {
            outcome = await command.ExecuteAsync(invocation, ct).ConfigureAwait(false);
        }
        // Only the end of what was asked for passes: a store's own time-out is a failure like any other.
        catch (Exception ex) when (ex is not OutOfMemoryException && !(ex is OperationCanceledException && ct.IsCancellationRequested))
        {
            _auditLogger.LogFailure(ex, rawCommand, caller.CharacterName);
            return CommandOutcome.Fail(CommandFeedbackCode.Failed, command.Descriptor.Name);
        }

        _auditLogger.LogResult(caller, rawCommand, outcome.Code);
        return outcome;
    }
}
