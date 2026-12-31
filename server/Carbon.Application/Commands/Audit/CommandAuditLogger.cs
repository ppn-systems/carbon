// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Social.Commands;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Commands.Audit;

/// <summary>
/// Structured command audit logger for compliance and admin forensics (ADR-065).
/// </summary>
public sealed class CommandAuditLogger
{
    private readonly ILogger? _logger;

    /// <summary>Initializes a new instance of the <see cref="CommandAuditLogger"/> class.</summary>
    public CommandAuditLogger(ILogger? logger) => _logger = logger;

    /// <summary>Logs an evaluated slash command and its resulting feedback code.</summary>
    public void LogResult(CommandCaller caller, string rawCommand, CommandFeedbackCode code)
    {
        ArgumentNullException.ThrowIfNull(caller);
        if (_logger is null || !_logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        _logger.LogInformation(
            "[CommandAudit] Caller={Caller} (Account={AccountId}, Role={Role}, Console={Console}) Command={Raw} -> {Code}",
            caller.CharacterName,
            caller.AccountId,
            caller.Role.Slug,
            caller.IsConsole,
            LogText.Escape(rawCommand),
            code);
    }

    /// <summary>Logs an unhandled exception thrown while running a command handler.</summary>
    public void LogFailure(Exception ex, string rawCommand, string callerName) =>
        _logger?.LogError(ex, "[CommandAudit] Unhandled failure running '{Command}' for {Caller}", LogText.Escape(rawCommand), callerName);
}
