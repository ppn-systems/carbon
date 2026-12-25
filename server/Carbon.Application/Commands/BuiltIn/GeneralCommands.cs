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
using Carbon.Application.Commands.Binding;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// General informational and social announcement slash commands (<c>/help</c>, <c>/list</c>, <c>/say</c>, <c>/seed</c>, <c>/pos</c>).
/// </summary>
public sealed class GeneralCommands
{
    private const int PageSize = 7;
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

    /// <summary>Creates the general commands.</summary>
    internal IReadOnlyList<ISlashCommand> CreateCommands(CommandBinder binder) =>
    [
        new BuiltInSlashCommand(binder, "help", CommandPermissions.Help, this.HelpGrammar(), this.ExecuteHelpAsync, aliases: ["?"]),
        new BuiltInSlashCommand(binder, "list", CommandPermissions.List, CommandGrammar.Bare, this.ExecuteListAsync, aliases: ["who"]),
        new BuiltInSlashCommand(binder, "say", CommandPermissions.Say, new CommandGrammar(
            [CommandParameter.Required("message", CommandArgumentKind.Text)]), this.ExecuteSayAsync, aliases: ["broadcast"]),
        new BuiltInSlashCommand(binder, "seed", CommandPermissions.Seed, CommandGrammar.Bare, this.ExecuteSeedAsync),
        new BuiltInSlashCommand(binder, "pos", CommandPermissions.Pos, new CommandGrammar([CommandParameter.Self()]), this.ExecutePosAsync),
        new BuiltInSlashCommand(binder, "bounty", CommandPermissions.Bounty, CommandGrammar.Bare, this.ExecuteBountyAsync),
    ];

    private CommandGrammar HelpGrammar() => new(
    [
        CommandParameter.Optional("page", CommandArgumentKind.Number, new ArgumentReader(
            static word => int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
            static (word, _) => int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out int page) && page >= 1
                ? page
                : null,
            invocation => "1.." + TotalPages(this.Allowed(invocation.Caller).Count).ToString(CultureInfo.InvariantCulture))),
    ]);

    private static int TotalPages(int commandCount) => Math.Max(1, (commandCount + PageSize - 1) / PageSize);

    private List<CommandDescriptor> Allowed(CommandCaller caller)
    {
        IReadOnlyList<ISlashCommand> all = _getCommands();
        List<CommandDescriptor> allowed = new(all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            CommandDescriptor desc = all[i].Descriptor;
            if (_authorization.CanExecute(caller, desc.PermissionNode))
            {
                allowed.Add(desc);
            }
        }

        return allowed;
    }

    private Task<CommandOutcome> ExecuteHelpAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        List<CommandDescriptor> allowed = this.Allowed(invocation.Caller);
        int totalPages = TotalPages(allowed.Count);
        int page = Math.Min(arguments.ValueOr("page", 1), totalPages);

        int start = (page - 1) * PageSize;
        int end = Math.Min(allowed.Count, start + PageSize);
        string pageText = page.ToString(CultureInfo.InvariantCulture);
        string totalText = totalPages.ToString(CultureInfo.InvariantCulture);
        string countText = allowed.Count.ToString(CultureInfo.InvariantCulture);

        if (!invocation.Caller.IsConsole)
        {
            List<CommandOutcome> entries = new(Math.Max(0, end - start));
            for (int i = start; i < end; i++)
            {
                entries.Add(CommandOutcome.Ok(CommandFeedbackCode.HelpEntry, allowed[i].Usage));
            }

            CommandOutcome header = CommandOutcome.Ok(CommandFeedbackCode.HelpHeader, pageText, totalText, countText);
            return Task.FromResult(entries.Count > 0 ? header.WithAdditionalLines(entries) : header);
        }

        List<string> usages = new(Math.Max(0, end - start));
        for (int i = start; i < end; i++)
        {
            usages.Add(allowed[i].Usage);
        }

        return Task.FromResult(CommandOutcome.Ok(CommandFeedbackCode.HelpHeader, pageText, totalText, countText, string.Join(" | ", usages)));
    }

    private Task<CommandOutcome> ExecuteListAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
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

    private Task<CommandOutcome> ExecuteSayAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        _chatModeration.BroadcastAnnouncement(invocation.Caller.CharacterName, arguments.Word("message")!);
        return Task.FromResult(new CommandOutcome(CommandFeedbackCode.None, IsError: false));
    }

    private Task<CommandOutcome> ExecuteSeedAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        Task.FromResult(CommandOutcome.Ok(
            CommandFeedbackCode.Seed,
            _world.GetWorldSeed(invocation.Caller.ConnectionId).ToString(CultureInfo.InvariantCulture)));

    private Task<CommandOutcome> ExecutePosAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.QueryPosition, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                ct: token).ConfigureAwait(false);

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.Pos, res.Arg1, res.Arg2, res.Arg3, res.Arg0)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct);

    private Task<CommandOutcome> ExecuteBountyAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        WorldEnvironmentSnapshot env = _world.GetEnvironmentSnapshot();
        int day = Math.Max(1, WorldProgression.ComputeDayNumber(env.ServerTick, env.TimeOffsetTicks, _tickRate));
        return Task.FromResult(CommandOutcome.Ok(
            CommandFeedbackCode.BountySummary,
            day.ToString(CultureInfo.InvariantCulture),
            "daily_board"));
    }
}
