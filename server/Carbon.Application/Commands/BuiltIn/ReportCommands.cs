// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Chat;
using Carbon.Contracts.Social;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// <c>/report &lt;player&gt; &lt;reason&gt;</c>: writes one warning with the reported player's recent chat lines and tells
/// the players who may mute. Nothing is stored and the reported player is told nothing.
/// </summary>
public sealed class ReportCommands
{
    /// <summary>The longest reason a report takes.</summary>
    public const int MaxReasonLength = 200;

    /// <summary>The reports one account may send within <see cref="Window"/>.</summary>
    public const int MaxReports = 3;

    private const string Syntax = "/report <player> <reason>";
    private const int PruneAbove = 1024;

    /// <summary>The time <see cref="MaxReports"/> is counted over.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    private readonly IChatEvidence _evidence;
    private readonly IOnlinePlayerRoster _roster;
    private readonly IConnectionRoleTracker _roles;
    private readonly ISystemNoticeService _notices;
    private readonly TimeProvider _time;
    private readonly ILogger? _logger;
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, Queue<DateTimeOffset>> _sent = [];

    /// <summary>Initializes a new instance of the <see cref="ReportCommands"/> class.</summary>
    public ReportCommands(
        IChatEvidence evidence,
        IOnlinePlayerRoster roster,
        IConnectionRoleTracker roles,
        ISystemNoticeService notices,
        TimeProvider time,
        ILogger? logger)
    {
        _evidence = evidence ?? throw new ArgumentNullException(nameof(evidence));
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _roles = roles ?? throw new ArgumentNullException(nameof(roles));
        _notices = notices ?? throw new ArgumentNullException(nameof(notices));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _logger = logger;
    }

    /// <summary>Creates the command descriptor and handler.</summary>
    public IReadOnlyList<ISlashCommand> CreateCommands() =>
    [
        new DelegateSlashCommand(new CommandDescriptor("report", [], Syntax, CommandPermissions.Report, AllowConsole: false), this.ExecuteReportAsync),
    ];

    private Task<CommandOutcome> ExecuteReportAsync(CommandInvocation invocation, CancellationToken ct) =>
        Task.FromResult(this.Report(invocation));

    private CommandOutcome Report(CommandInvocation invocation)
    {
        string reason = invocation.Args.Length >= 2 ? string.Join(' ', invocation.Args[1..]).Trim() : string.Empty;
        // Moderators read the reason as chat text, so it is cleaned as a chat line is.
        if (reason.Length <= MaxReasonLength * 4)
        {
            if (!ChatTextSanitizer.TryClean(reason, MaxReasonLength * 4, out reason))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, Syntax);
            }
        }

        if (reason.Length > MaxReasonLength)
        {
            return CommandOutcome.Fail(
                CommandFeedbackCode.InvalidArgument,
                reason.Length.ToString(CultureInfo.InvariantCulture),
                MaxReasonLength.ToString(CultureInfo.InvariantCulture));
        }

        CommandCaller caller = invocation.Caller;
        _ = _roster.TryFindOnlinePlayer(caller.CharacterName, out OnlinePlayerEntry self);
        if (!_evidence.TryGetReportSubject(invocation.Args[0], self.CharacterId, out ReportSubject target))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, invocation.Args[0]);
        }

        if (string.Equals(target.Name, caller.CharacterName, StringComparison.OrdinalIgnoreCase) || target.AccountId == caller.AccountId)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.ReportSelf);
        }

        if (!this.TryCount(caller.AccountId))
        {
            return CommandOutcome.Fail(
                CommandFeedbackCode.ReportLimit,
                MaxReports.ToString(CultureInfo.InvariantCulture),
                ((int)Window.TotalMinutes).ToString(CultureInfo.InvariantCulture));
        }

        this.Write(caller, target, reason);
        this.TellModerators(caller, target, reason);
        return CommandOutcome.Ok(CommandFeedbackCode.ReportSent, target.Name);
    }

    private void Write(CommandCaller caller, in ReportSubject target, string reason)
    {
        if (_logger is null || !_logger.IsEnabled(LogLevel.Warning))
        {
            return;
        }

        StringBuilder lines = new();
        for (int i = 0; i < target.Lines.Count; i++)
        {
            ReportedChatLine line = target.Lines[i];
            _ = lines.Append(i == 0 ? "[" : " | [")
                .Append(line.AtUtc.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss'Z'", CultureInfo.InvariantCulture))
                .Append(' ')
                .Append(line.Channel)
                .Append("] ")
                .Append(LogText.Escape(line.Text));
        }

        _logger.LogWarning(
            "[Report] Reporter={Reporter} ReporterAccount={ReporterAccount} Target={Target} TargetAccount={TargetAccount} Reason={Reason} Lines={Lines}",
            caller.CharacterName,
            caller.AccountId,
            target.Name,
            target.AccountId,
            LogText.Escape(reason),
            lines.ToString());
    }

    private void TellModerators(CommandCaller caller, in ReportSubject target, string reason)
    {
        List<OnlinePlayerEntry> online = [];
        _roster.CollectOnlinePlayers(online);
        for (int i = 0; i < online.Count; i++)
        {
            ulong connectionId = online[i].ConnectionId;
            if (connectionId != target.ConnectionId && _roles.ResolveConnectionRole(connectionId).HasPermission(CommandPermissions.Mute))
            {
                _notices.Notify(connectionId, SystemNoticeKind.PlayerReported, caller.CharacterName, target.Name, reason);
            }
        }
    }

    // Only a report that is written counts.
    private bool TryCount(Guid accountId)
    {
        DateTimeOffset now = _time.GetUtcNow();
        lock (_gate)
        {
            if (_sent.Count > PruneAbove)
            {
                this.Prune(now);
            }

            if (!_sent.TryGetValue(accountId, out Queue<DateTimeOffset>? sent))
            {
                sent = new Queue<DateTimeOffset>(MaxReports);
                _sent[accountId] = sent;
            }

            while (sent.Count > 0 && now - sent.Peek() >= Window)
            {
                _ = sent.Dequeue();
            }

            if (sent.Count >= MaxReports)
            {
                return false;
            }

            sent.Enqueue(now);
            return true;
        }
    }

    private void Prune(DateTimeOffset now)
    {
        List<Guid> idle = [];
        foreach (KeyValuePair<Guid, Queue<DateTimeOffset>> kvp in _sent)
        {
            if (kvp.Value.Count == 0 || now - kvp.Value.ToArray()[^1] >= Window)
            {
                idle.Add(kvp.Key);
            }
        }

        foreach (Guid id in idle)
        {
            _ = _sent.Remove(id);
        }
    }
}
