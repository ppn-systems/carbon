// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Social;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Commands;

/// <summary>
/// Thread-safe slash command parser, RBAC enforcer, rate limiter, and audit logger (ADR-065).
/// </summary>
public sealed class CommandDispatcher : ICommandDispatcher
{
    private const int RateWindowMaxCommands = 8;
    private static readonly TimeSpan s_rateWindow = TimeSpan.FromSeconds(4);

    private readonly CommandServices _services;
    private readonly IReadOnlyList<RegisteredCommand> _ordered;
    private readonly FrozenDictionary<string, RegisteredCommand> _byVerb;
    private readonly ConcurrentDictionary<ulong, RateBucket> _rateLimits = new();

    /// <summary>Initializes a new instance of the <see cref="CommandDispatcher"/> class.</summary>
    public CommandDispatcher(CommandServices services, IReadOnlyList<RegisteredCommand> commands)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        ArgumentNullException.ThrowIfNull(commands);

        _ordered = commands;
        Dictionary<string, RegisteredCommand> map = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < commands.Count; i++)
        {
            RegisteredCommand cmd = commands[i];
            map[cmd.Descriptor.Name] = cmd;
            if (!cmd.Descriptor.Aliases.IsDefaultOrEmpty)
            {
                for (int a = 0; a < cmd.Descriptor.Aliases.Length; a++)
                {
                    map[cmd.Descriptor.Aliases[a]] = cmd;
                }
            }
        }

        _byVerb = map.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Gets the ordered registered commands (used by <c>/help</c>).</summary>
    internal IReadOnlyList<RegisteredCommand> Commands => _ordered;

    /// <summary>Pushes filtered <see cref="Contracts.Social.S2C.CommandTreeSync"/> to one connection if online.</summary>
    public void SyncCommandTreeToConnection(ulong connectionId, string characterName)
    {
        if (!_services.RoleTracker.TryGetCaller(connectionId, characterName, out CommandCaller? caller) || caller is null)
        {
            return;
        }

        _services.OutboundSink.SendCommandTree(connectionId, this.BuildCommandTree(caller));
    }

    /// <summary>Pushes refreshed <see cref="Contracts.Social.S2C.CommandTreeSync"/> entries to every active connection.</summary>
    public void BroadcastCommandTrees()
    {
        List<OnlinePlayerEntry> players = [];
        _services.Roster.CollectOnlinePlayers(players);
        for (int i = 0; i < players.Count; i++)
        {
            OnlinePlayerEntry entry = players[i];
            if (_services.RoleTracker.TryGetCaller(entry.ConnectionId, entry.Name, out CommandCaller? caller) && caller is not null)
            {
                _services.OutboundSink.SendCommandTree(entry.ConnectionId, this.BuildCommandTree(caller));
            }
        }
    }

    /// <inheritdoc/>
    public string[] BuildCommandTree(CommandCaller caller)
    {
        ArgumentNullException.ThrowIfNull(caller);
        List<string> entries = [];
        for (int i = 0; i < _ordered.Count; i++)
        {
            CommandDescriptor desc = _ordered[i].Descriptor;
            if (_services.Authorization.CanExecute(caller, desc.PermissionNode))
            {
                entries.Add(desc.ToWireEntry());
            }
        }

        return [.. entries];
    }

    /// <inheritdoc/>
    public void ClearConnection(ulong connectionId) =>
        _ = _rateLimits.TryRemove(connectionId, out _);

    /// <inheritdoc/>
    public async Task<CommandOutcome> ExecuteAsync(CommandCaller caller, string rawCommand, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(caller);
        CommandTokenizeStatus tokenStatus = CommandTokenizer.Tokenize(rawCommand, out string verb, out string[] args);
        if (tokenStatus == CommandTokenizeStatus.Empty)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/help");
        }

        if (tokenStatus == CommandTokenizeStatus.TooLong)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, rawCommand.Length.ToString(System.Globalization.CultureInfo.InvariantCulture), ChatLimits.MaxCommandLength.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        if (tokenStatus == CommandTokenizeStatus.UnclosedQuote)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "\"...\"");
        }

        if (!caller.IsConsole && !this.TryConsumeRateSlot(caller.ConnectionId))
        {
            this.LogAudit(caller, rawCommand, CommandFeedbackCode.RateLimited);
            return CommandOutcome.Fail(CommandFeedbackCode.RateLimited);
        }

        if (!_byVerb.TryGetValue(verb, out RegisteredCommand? registered))
        {
            this.LogAudit(caller, rawCommand, CommandFeedbackCode.UnknownCommand);
            return CommandOutcome.Fail(CommandFeedbackCode.UnknownCommand, verb);
        }

        if (!_services.Authorization.CanExecute(caller, registered.Descriptor.PermissionNode))
        {
            this.LogAudit(caller, rawCommand, CommandFeedbackCode.PermissionDenied);
            return CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, registered.Descriptor.Name);
        }

        CommandExecutionContext ctx = new(caller, verb, args, rawCommand, _services, this);
        CommandOutcome outcome;
        try
        {
            outcome = await registered.ExecuteAsync(ctx, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            _services.Logger?.LogError(ex, "[CommandAudit] Unhandled failure running '{Command}' for {Caller}", rawCommand, caller.CharacterName);
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, registered.Descriptor.Syntax);
        }

        this.LogAudit(caller, rawCommand, outcome.Code);
        return outcome;
    }

    private bool TryConsumeRateSlot(ulong connectionId)
    {
        DateTimeOffset now = _services.Time.GetUtcNow();
        RateBucket bucket = _rateLimits.GetOrAdd(connectionId, static _ => new RateBucket());
        return bucket.TryConsume(now);
    }

    private void LogAudit(CommandCaller caller, string rawCommand, CommandFeedbackCode code)
    {
        if (_services.Logger is not { } logger || !logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        logger.LogInformation(
            "[CommandAudit] Caller={Caller} (Account={AccountId}, Role={Role}, Console={Console}) Command={Raw} -> {Code}",
            caller.CharacterName,
            caller.AccountId,
            caller.Role.Id,
            caller.IsConsole,
            rawCommand,
            code);
    }

    private sealed class RateBucket
    {
        private readonly Queue<DateTimeOffset> _timestamps = new(RateWindowMaxCommands);
        private readonly Lock _gate = new();

        public bool TryConsume(DateTimeOffset now)
        {
            lock (_gate)
            {
                DateTimeOffset cutoff = now - s_rateWindow;
                while (_timestamps.Count > 0 && _timestamps.Peek() <= cutoff)
                {
                    _ = _timestamps.Dequeue();
                }

                if (_timestamps.Count >= RateWindowMaxCommands)
                {
                    return false;
                }

                _timestamps.Enqueue(now);
                return true;
            }
        }
    }
}
