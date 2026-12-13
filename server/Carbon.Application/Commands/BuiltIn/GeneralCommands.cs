// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.Commands.Resolution;
using Carbon.Maps.Generators;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// General informational and social announcement slash commands (<c>/help</c>, <c>/list</c>, <c>/say</c>, <c>/seed</c>, <c>/pos</c>).
/// </summary>
public sealed class GeneralCommands
{
    private readonly Func<IReadOnlyList<ISlashCommand>> _getCommands;
    private readonly ICommandAuthorization _authorization;
    private readonly IOnlinePlayerRoster _roster;
    private readonly IChatModerationService _chatModeration;
    private readonly IWorldAdminService _world;
    private readonly ushort _tickRate;

    /// <summary>Initializes a new instance of the <see cref="GeneralCommands"/> class.</summary>
    public GeneralCommands(
        Func<IReadOnlyList<ISlashCommand>> getCommands,
        ICommandAuthorization authorization,
        IOnlinePlayerRoster roster,
        IChatModerationService chatModeration,
        IWorldAdminService world,
        ushort tickRate = 30)
    {
        _getCommands = getCommands ?? throw new ArgumentNullException(nameof(getCommands));
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _chatModeration = chatModeration ?? throw new ArgumentNullException(nameof(chatModeration));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _tickRate = tickRate == 0 ? (ushort)30 : tickRate;
    }

    /// <summary>Creates the general command descriptors and handlers.</summary>
    public IReadOnlyList<ISlashCommand> CreateCommands() =>
    [
        new DelegateSlashCommand(new CommandDescriptor("help", ["?"], "/help [page]", CommandPermissions.Help), this.ExecuteHelpAsync),
        new DelegateSlashCommand(new CommandDescriptor("list", ["who"], "/list", CommandPermissions.List), this.ExecuteListAsync),
        new DelegateSlashCommand(new CommandDescriptor("say", ["broadcast"], "/say <message>", CommandPermissions.Say), this.ExecuteSayAsync),
        new DelegateSlashCommand(new CommandDescriptor("seed", [], "/seed", CommandPermissions.Seed), this.ExecuteSeedAsync),
        new DelegateSlashCommand(new CommandDescriptor("pos", [], "/pos [player]", CommandPermissions.Pos), this.ExecutePosAsync),
        new DelegateSlashCommand(new CommandDescriptor("bounty", [], "/bounty", CommandPermissions.Bounty), this.ExecuteBountyAsync),
    ];

    private Task<CommandOutcome> ExecuteHelpAsync(CommandInvocation invocation, CancellationToken ct)
    {
        const int pageSize = 7;
        IReadOnlyList<ISlashCommand> all = _getCommands();
        List<CommandDescriptor> allowed = new(all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            CommandDescriptor desc = all[i].Descriptor;
            if (_authorization.CanExecute(invocation.Caller, desc.PermissionNode))
            {
                allowed.Add(desc);
            }
        }

        int totalPages = Math.Max(1, (allowed.Count + pageSize - 1) / pageSize);
        int page = 1;
        if (invocation.Args.Length >= 1 && (!int.TryParse(invocation.Args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out page) || page < 1))
        {
            return Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[0], "1.." + totalPages.ToString(CultureInfo.InvariantCulture)));
        }

        if (page > totalPages)
        {
            page = totalPages;
        }

        int start = (page - 1) * pageSize;
        int end = Math.Min(allowed.Count, start + pageSize);
        string pageText = page.ToString(CultureInfo.InvariantCulture);
        string totalText = totalPages.ToString(CultureInfo.InvariantCulture);
        string countText = allowed.Count.ToString(CultureInfo.InvariantCulture);

        if (!invocation.Caller.IsConsole)
        {
            List<CommandOutcome> entries = new(Math.Max(0, end - start));
            for (int i = start; i < end; i++)
            {
                entries.Add(CommandOutcome.Ok(CommandFeedbackCode.HelpEntry, allowed[i].Syntax));
            }

            CommandOutcome header = CommandOutcome.Ok(CommandFeedbackCode.HelpHeader, pageText, totalText, countText);
            return Task.FromResult(entries.Count > 0 ? header.WithAdditionalLines(entries) : header);
        }

        List<string> usages = new(Math.Max(0, end - start));
        for (int i = start; i < end; i++)
        {
            usages.Add(allowed[i].Syntax);
        }

        return Task.FromResult(CommandOutcome.Ok(CommandFeedbackCode.HelpHeader, pageText, totalText, countText, string.Join(" | ", usages)));
    }

    private Task<CommandOutcome> ExecuteListAsync(CommandInvocation invocation, CancellationToken ct)
    {
        List<OnlinePlayerEntry> players = [];
        _roster.CollectOnlinePlayers(players);
        players.Sort(static (a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        List<string> names = new(players.Count);
        for (int i = 0; i < players.Count; i++)
        {
            names.Add(players[i].Name);
        }

        return Task.FromResult(CommandOutcome.Ok(
            CommandFeedbackCode.List,
            players.Count.ToString(CultureInfo.InvariantCulture),
            string.Join(", ", names)));
    }

    private Task<CommandOutcome> ExecuteSayAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length == 0)
        {
            return Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/say <message>"));
        }

        string msg = string.Join(' ', invocation.Args);
        _chatModeration.BroadcastAnnouncement(invocation.Caller.CharacterName, msg);
        return Task.FromResult(new CommandOutcome(CommandFeedbackCode.None, IsError: false));
    }

    private Task<CommandOutcome> ExecuteSeedAsync(CommandInvocation invocation, CancellationToken ct) =>
        Task.FromResult(CommandOutcome.Ok(
            CommandFeedbackCode.Seed,
            _world.GetWorldSeed(invocation.Caller.ConnectionId).ToString(CultureInfo.InvariantCulture)));

    private async Task<CommandOutcome> ExecutePosAsync(CommandInvocation invocation, CancellationToken ct)
    {
        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args.Length >= 1 ? invocation.Args[0] : null,
            missingMeansSelf: true,
            "/pos <player>",
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        return await CommandTargetResolver.ForEachAsync(
            resolved.Targets,
            async (target, token) =>
            {
                WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                    new WorldAdminRequest(WorldAdminActionKind.QueryPosition, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                    ct: token).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.Pos, res.Arg1, res.Arg2, res.Arg3, res.Arg0)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private Task<CommandOutcome> ExecuteBountyAsync(CommandInvocation invocation, CancellationToken ct)
    {
        WorldEnvironmentSnapshot env = _world.GetEnvironmentSnapshot();
        int day = Math.Max(1, WorldProgression.ComputeDayNumber(env.ServerTick, env.TimeOffsetTicks, _tickRate));
        return Task.FromResult(CommandOutcome.Ok(
            CommandFeedbackCode.BountySummary,
            day.ToString(CultureInfo.InvariantCulture),
            "daily_board"));
    }
}
