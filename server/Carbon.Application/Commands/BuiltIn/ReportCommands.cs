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
using Carbon.Application.Commands.Audit;
using Carbon.Application.Commands.Binding;
using Carbon.Application.World.Core.Text;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Notices;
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

    private readonly IChatEvidence _evidence;
    private readonly IOnlinePlayerRoster _roster;
    private readonly IConnectionRoleTracker _roles;
    private readonly ISystemNoticeService _notices;
    private readonly ReportQuota _quota;
    private readonly ILogger? _logger;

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
        _quota = new ReportQuota(time);
        _logger = logger;
    }

    /// <summary>Creates the command.</summary>
    internal IReadOnlyList<ISlashCommand> CreateCommands(CommandBinder binder) =>
    [
        new BuiltInSlashCommand(binder, "report", CommandPermissions.Report, new CommandGrammar(
            [
                CommandParameter.Required("player", CommandArgumentKind.Name),
                CommandParameter.Required("reason", CommandArgumentKind.Text),
            ]), this.ExecuteReportAsync, allowConsole: false),
    ];

    private Task<CommandOutcome> ExecuteReportAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        Task.FromResult(this.Report(invocation, arguments));

    private CommandOutcome Report(CommandInvocation invocation, CommandArguments arguments)
    {
        string name = arguments.Word("player")!;
        string reason = arguments.Word("reason")!.Trim();
        // Moderators read the reason as chat text, so it is cleaned as a chat line is.
        if (reason.Length <= MaxReasonLength * 4)
        {
            if (!ChatTextSanitizer.TryClean(reason, MaxReasonLength * 4, out reason))
            {
                return arguments.Misused();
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
        // A caller with no character in the world has no lines of their own, and their account name may be another's character.
        if (!_roster.TryGetCharacterName(caller.ConnectionId, out string reporter) || !_roster.TryFindOnlinePlayer(reporter, out OnlinePlayerEntry self))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetUnavailable, name);
        }

        if (!_evidence.TryGetReportSubject(name, self.CharacterId, out ReportSubject target))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, name);
        }

        if (string.Equals(target.Name, reporter, StringComparison.OrdinalIgnoreCase) || target.AccountId == caller.AccountId)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.ReportSelf);
        }

        // Only a report that is written counts.
        if (!_quota.TrySpend(caller.AccountId))
        {
            return CommandOutcome.Fail(
                CommandFeedbackCode.ReportLimit,
                ReportQuota.MaxReports.ToString(CultureInfo.InvariantCulture),
                ((int)ReportQuota.Window.TotalMinutes).ToString(CultureInfo.InvariantCulture));
        }

        this.Write(reporter, caller.AccountId, target, reason);
        this.TellModerators(reporter, target, reason);
        return CommandOutcome.Ok(CommandFeedbackCode.ReportSent, target.Name);
    }

    private void Write(string reporter, Guid reporterAccount, in ReportSubject target, string reason)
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
            reporter,
            reporterAccount,
            target.Name,
            target.AccountId,
            LogText.Escape(reason),
            lines.ToString());
    }

    private void TellModerators(string reporter, in ReportSubject target, string reason)
    {
        List<OnlinePlayerEntry> online = [];
        _roster.CollectOnlinePlayers(online);
        for (int i = 0; i < online.Count; i++)
        {
            ulong connectionId = online[i].ConnectionId;
            if (connectionId != target.ConnectionId && _roles.ResolveConnectionRole(connectionId).HasPermission(CommandPermissions.Mute))
            {
                _notices.Notify(connectionId, SystemNoticeKind.PlayerReported, reporter, target.Name, reason);
            }
        }
    }
}
