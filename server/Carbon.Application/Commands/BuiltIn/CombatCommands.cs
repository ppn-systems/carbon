// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Commands.Binding;
using Carbon.Application.Commands.Selectors;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Commands;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands.Resolution;
using Carbon.Application.Commands.Parsing;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// Combat, status-effect, creature-spawning, and vitality slash commands
/// (<c>/summon</c>, <c>/kill</c>, <c>/heal</c>, <c>/feed</c>, <c>/effect</c>, <c>/god</c>).
/// </summary>
public sealed class CombatCommands
{
    private readonly IOnlinePlayerRoster _roster;
    private readonly IWorldAdminService _world;

    /// <summary>Initializes a new instance of the <see cref="CombatCommands"/> class.</summary>
    public CombatCommands(IOnlinePlayerRoster roster, IWorldAdminService world)
    {
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _world = world ?? throw new ArgumentNullException(nameof(world));
    }

    private const string Monsters = "monsters";
    private const string Clear = "clear";

    /// <summary>Creates the combat commands.</summary>
    internal IReadOnlyList<ISlashCommand> CreateCommands(CommandBinder binder) =>
    [
        new BuiltInSlashCommand(binder, "summon", CommandPermissions.Summon, SummonGrammar(), this.ExecuteSummonAsync),
        new BuiltInSlashCommand(binder, "kill", CommandPermissions.Kill, new CommandGrammar(
            [CommandParameter.Self(CommandArgumentKind.Targets) with { Words = [Monsters] }]), this.ExecuteKillAsync),
        new BuiltInSlashCommand(binder, "heal", CommandPermissions.Heal, new CommandGrammar([CommandParameter.Self()]), this.ExecuteHealAsync),
        new BuiltInSlashCommand(binder, "feed", CommandPermissions.Feed, new CommandGrammar([CommandParameter.Self()]), this.ExecuteFeedAsync),
        new BuiltInSlashCommand(binder, "effect", CommandPermissions.Effect, EffectGrammar(), this.ExecuteEffectAsync),
        new BuiltInSlashCommand(binder, "god", CommandPermissions.God, new CommandGrammar(
            [CommandParameter.Self(), CommandParameter.Optional("switch", CommandArgumentKind.None, ArgumentReaders.Toggle) with { Words = SwitchWords.Offered }]),
            this.ExecuteGodAsync),
        new BuiltInSlashCommand(binder, "gamemode", CommandPermissions.GameMode, new CommandGrammar(
            [
                CommandParameter.Required("mode", CommandArgumentKind.None, ArgumentReaders.GameMode) with { Words = GameModeWords.Offered },
                CommandParameter.Self(),
            ]), this.ExecuteGameModeAsync, aliases: ["gm"]),
    ];

    private static CommandGrammar SummonGrammar()
    {
        CommandParameter monster = CommandParameter.Required("monster", CommandArgumentKind.Monster);
        CommandParameter count = CommandParameter.Optional("count", CommandArgumentKind.Number, ArgumentReaders.Whole(1L, "1..20"));
        return new CommandGrammar(
            [monster, count],
            [
                monster,
                CommandParameter.Required("x", CommandArgumentKind.Coordinate, ArgumentReaders.Coordinate),
                CommandParameter.Required("y", CommandArgumentKind.Coordinate, ArgumentReaders.Coordinate),
                count,
            ]);
    }

    private static CommandGrammar EffectGrammar()
    {
        CommandParameter clear = CommandParameter.Keyword("action", Clear);
        return new CommandGrammar(
            [clear, CommandParameter.Self()],
            [CommandParameter.Required("player", CommandArgumentKind.Players) with { IsSelf = true }, clear],
            [
                CommandParameter.Self(),
                CommandParameter.Required("effect", CommandArgumentKind.Effect),
                CommandParameter.Optional("seconds", CommandArgumentKind.Number, ArgumentReaders.PositiveNumber),
                CommandParameter.Optional("level", CommandArgumentKind.Number, ArgumentReaders.Whole(1L, "1..10")),
            ])
        {
            TargetWhenOnline = true,
        };
    }

    private async Task<CommandOutcome> ExecuteSummonAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        string monster = arguments.Word("monster")!;
        long count = arguments.ValueOr("count", 1L);
        float posX = 0f;
        float posY = 0f;
        long posFlags = 0L;
        if (arguments.Has("x"))
        {
            RelativeCoordinate x = arguments.ValueOr("x", default(RelativeCoordinate));
            RelativeCoordinate y = arguments.ValueOr("y", default(RelativeCoordinate));
            posX = x.Value;
            posY = y.Value;
            posFlags = 1L | (x.IsRelative ? 2L : 0L) | (y.IsRelative ? 4L : 0L);
        }

        WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.SummonCreature, invocation.Caller.ConnectionId, StringArg0: monster, FloatArg0: posX, FloatArg1: posY, IntArg0: count, IntArg1: posFlags),
            ct: ct).ConfigureAwait(false);

        if (res.Status == OpStatus.Invalid)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.MonsterNotFound, monster);
        }

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.MonsterSummoned, res.Arg1, res.Arg0, res.Arg2.Length > 0 ? res.Arg2 : "1")
            : WorldFailureMapper.Map(res, monster);
    }

    private async Task<CommandOutcome> ExecuteKillAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        string? token = arguments.Word("player");
        if (string.Equals(token, Monsters, StringComparison.OrdinalIgnoreCase))
        {
            WorldAdminOutcome mobRes = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.KillTarget, invocation.Caller.ConnectionId, StringArg0: Monsters),
                ct: ct).ConfigureAwait(false);
            return CommandOutcome.Ok(CommandFeedbackCode.MonstersCleared, mobRes.Arg0);
        }

        if (token is not null && TargetSelector.LooksLikeSelector(token))
        {
            if (!TargetSelector.TryParse(token, out TargetSelector? selector, out string? error) || selector is null)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, error ?? token, "@s|@p|@a|@r|@e");
            }

            if (selector.Kind == TargetSelectorKind.Self && invocation.Caller.IsConsole)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, arguments.ConsoleUsage);
            }

            if (selector.Kind == TargetSelectorKind.Entities)
            {
                WorldAdminOutcome entityRes = await _world.SubmitAdminActionAsync(
                    new WorldAdminRequest(WorldAdminActionKind.KillTarget, invocation.Caller.ConnectionId, StringArg0: token),
                    ct: ct).ConfigureAwait(false);
                if (entityRes.Status == OpStatus.Invalid)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, entityRes.Arg0.Length > 0 ? entityRes.Arg0 : token, "@s|@p|@a|@r|@e");
                }

                if (entityRes.Status == OpStatus.Ok)
                {
                    return entityRes.Arg1 == "player"
                        ? CommandOutcome.Ok(CommandFeedbackCode.PlayerKilled, entityRes.Arg0)
                        : CommandOutcome.Ok(CommandFeedbackCode.MonstersCleared, entityRes.Arg0);
                }

                return WorldFailureMapper.Map(entityRes, token);
            }
        }

        return await CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, cancel) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.KillTarget, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                ct: cancel).ConfigureAwait(false);

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.PlayerKilled, res.Arg0)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct).ConfigureAwait(false);
    }

    private Task<CommandOutcome> ExecuteHealAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        this.RunOnTargetsAsync(invocation, arguments, WorldAdminActionKind.HealPlayer, CommandFeedbackCode.Healed, ct);

    private Task<CommandOutcome> ExecuteFeedAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        this.RunOnTargetsAsync(invocation, arguments, WorldAdminActionKind.FeedPlayer, CommandFeedbackCode.Fed, ct);

    private Task<CommandOutcome> RunOnTargetsAsync(
        CommandInvocation invocation,
        CommandArguments arguments,
        WorldAdminActionKind action,
        CommandFeedbackCode done,
        CancellationToken ct) =>
        CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(action, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                ct: token).ConfigureAwait(false);

            return res.Status == OpStatus.Ok ? CommandOutcome.Ok(done, res.Arg0) : WorldFailureMapper.Map(res, target.Name);
        }, ct);

    private Task<CommandOutcome> ExecuteEffectAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        if (arguments.Has("action"))
        {
            return this.RunOnTargetsAsync(invocation, arguments, WorldAdminActionKind.ClearStatusEffects, CommandFeedbackCode.EffectCleared, ct);
        }

        string effect = arguments.Word("effect")!;
        float duration = arguments.ValueOr("seconds", 30f);
        long level = arguments.ValueOr("level", 1L);
        string levelText = level.ToString(CultureInfo.InvariantCulture);
        return CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.ApplyStatusEffect, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, StringArg0: effect, FloatArg0: duration, IntArg0: level),
                ct: token).ConfigureAwait(false);

            if (res.Status == OpStatus.Invalid)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.EffectNotFound, effect);
            }

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.EffectApplied, res.Arg0, res.Arg1, res.Arg2, res.Arg3.Length > 0 ? res.Arg3 : levelText)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct);
    }

    private Task<CommandOutcome> ExecuteGodAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        long mode = arguments.Has("switch") ? 1L : -1L;
        bool desired = arguments.ValueOr("switch", true);
        return CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.ToggleGodMode, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, IntArg0: mode, BoolArg: desired),
                ct: token).ConfigureAwait(false);

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.GodModeToggled, res.Arg0, res.Flag ? CommandFeedbackTokens.On : CommandFeedbackTokens.Off)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct);
    }

    private Task<CommandOutcome> ExecuteGameModeAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        bool creative = arguments.ValueOr("mode", false);
        return CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.SetGameMode, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, IntArg0: creative ? 1L : 0L, BoolArg: creative),
                ct: token).ConfigureAwait(false);

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.GameModeUpdated, res.Arg0, res.Flag ? CommandFeedbackTokens.Creative : CommandFeedbackTokens.Survival)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct);
    }
}
