// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Commands.Selectors;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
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

    /// <summary>Creates the combat command descriptors and handlers.</summary>
    public IReadOnlyList<ISlashCommand> CreateCommands() =>
    [
        new DelegateSlashCommand(new CommandDescriptor("summon", [], "/summon <monster> [x y] [count]", CommandPermissions.Summon), this.ExecuteSummonAsync),
        new DelegateSlashCommand(new CommandDescriptor("kill", [], "/kill [player|monsters]", CommandPermissions.Kill), this.ExecuteKillAsync),
        new DelegateSlashCommand(new CommandDescriptor("heal", [], "/heal [player]", CommandPermissions.Heal), this.ExecuteHealAsync),
        new DelegateSlashCommand(new CommandDescriptor("feed", [], "/feed [player]", CommandPermissions.Feed), this.ExecuteFeedAsync),
        new DelegateSlashCommand(new CommandDescriptor("effect", [], "/effect [player] <clear|effect> [seconds] [level]", CommandPermissions.Effect), this.ExecuteEffectAsync),
        new DelegateSlashCommand(new CommandDescriptor("god", [], "/god [player] [on|off]", CommandPermissions.God), this.ExecuteGodAsync),
        new DelegateSlashCommand(new CommandDescriptor("gamemode", ["gm"], "/gamemode <survival|creative> [player]", CommandPermissions.GameMode), this.ExecuteGameModeAsync),
    ];

    private async Task<CommandOutcome> ExecuteSummonAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/summon <monster> [count]");
        }

        long count = 1L;
        float posX = 0f;
        float posY = 0f;
        long posFlags = 0L;

        if (invocation.Args.Length >= 3 &&
            RelativeCoordinate.TryParse(invocation.Args[1], out RelativeCoordinate rx) &&
            RelativeCoordinate.TryParse(invocation.Args[2], out RelativeCoordinate ry))
        {
            if ((rx.IsRelative || ry.IsRelative) && invocation.Caller.IsConsole)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/summon <monster> <x> <y> [count]");
            }

            posX = rx.Value;
            posY = ry.Value;
            posFlags = 1L | (rx.IsRelative ? 2L : 0L) | (ry.IsRelative ? 4L : 0L);
            if (invocation.Args.Length >= 4 && (!long.TryParse(invocation.Args[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count <= 0L))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[3], "1..20");
            }
        }
        else if (invocation.Args.Length >= 2 && (!long.TryParse(invocation.Args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count <= 0L))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[1], "1..20");
        }

        WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.SummonCreature, invocation.Caller.ConnectionId, StringArg0: invocation.Args[0], FloatArg0: posX, FloatArg1: posY, IntArg0: count, IntArg1: posFlags),
            ct: ct).ConfigureAwait(false);

        if (res.Status == OpStatus.Invalid)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.MonsterNotFound, invocation.Args[0]);
        }

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.MonsterSummoned, res.Arg1, res.Arg0, res.Arg2.Length > 0 ? res.Arg2 : "1")
            : WorldFailureMapper.Map(res, invocation.Args[0]);
    }

    private async Task<CommandOutcome> ExecuteKillAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length >= 1 && string.Equals(invocation.Args[0], "monsters", StringComparison.OrdinalIgnoreCase))
        {
            WorldAdminOutcome mobRes = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.KillTarget, invocation.Caller.ConnectionId, StringArg0: "monsters"),
                ct: ct).ConfigureAwait(false);
            return CommandOutcome.Ok(CommandFeedbackCode.MonstersCleared, mobRes.Arg0);
        }

        if (invocation.Args.Length >= 1 && TargetSelector.LooksLikeSelector(invocation.Args[0]))
        {
            if (!TargetSelector.TryParse(invocation.Args[0], out TargetSelector? selector, out string? error) || selector is null)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, error ?? invocation.Args[0], "@s|@p|@a|@r|@e");
            }

            if (selector.Kind == TargetSelectorKind.Self && invocation.Caller.IsConsole)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/kill <player|monsters>");
            }

            if (selector.Kind == TargetSelectorKind.Entities)
            {
                WorldAdminOutcome entityRes = await _world.SubmitAdminActionAsync(
                    new WorldAdminRequest(WorldAdminActionKind.KillTarget, invocation.Caller.ConnectionId, StringArg0: invocation.Args[0]),
                    ct: ct).ConfigureAwait(false);
                if (entityRes.Status == OpStatus.Invalid)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, entityRes.Arg0.Length > 0 ? entityRes.Arg0 : invocation.Args[0], "@s|@p|@a|@r|@e");
                }

                if (entityRes.Status == OpStatus.Ok)
                {
                    return entityRes.Arg1 == "player"
                        ? CommandOutcome.Ok(CommandFeedbackCode.PlayerKilled, entityRes.Arg0)
                        : CommandOutcome.Ok(CommandFeedbackCode.MonstersCleared, entityRes.Arg0);
                }

                return WorldFailureMapper.Map(entityRes, invocation.Args[0]);
            }
        }

        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args.Length >= 1 ? invocation.Args[0] : null,
            missingMeansSelf: true,
            "/kill <player|monsters>",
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
                    new WorldAdminRequest(WorldAdminActionKind.KillTarget, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                    ct: token).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.PlayerKilled, res.Arg0)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteHealAsync(CommandInvocation invocation, CancellationToken ct)
    {
        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args.Length >= 1 ? invocation.Args[0] : null,
            missingMeansSelf: true,
            "/heal <player>",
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
                    new WorldAdminRequest(WorldAdminActionKind.HealPlayer, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                    ct: token).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.Healed, res.Arg0)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteFeedAsync(CommandInvocation invocation, CancellationToken ct)
    {
        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args.Length >= 1 ? invocation.Args[0] : null,
            missingMeansSelf: true,
            "/feed <player>",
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
                    new WorldAdminRequest(WorldAdminActionKind.FeedPlayer, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                    ct: token).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.Fed, res.Arg0)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteEffectAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length == 0)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/effect [player] <clear|effect> [seconds] [level]");
        }

        int argOffset = 0;
        string? rawTarget = null;

        if (!string.Equals(invocation.Args[0], "clear", StringComparison.OrdinalIgnoreCase) &&
            invocation.Args.Length >= 2 &&
            CommandTargetResolver.IsExplicitPlayerOrSelector(_roster, invocation.Args[0]))
        {
            rawTarget = invocation.Args[0];
            argOffset = 1;
        }

        if (string.Equals(invocation.Args[argOffset], "clear", StringComparison.OrdinalIgnoreCase))
        {
            if (argOffset == 0 && invocation.Args.Length >= 2)
            {
                rawTarget = invocation.Args[1];
            }

            CommandTargetResolver.Outcome clearTargets = await CommandTargetResolver.ResolvePlayersAsync(
                invocation.Caller,
                _roster,
                _world,
                rawTarget,
                missingMeansSelf: true,
                "/effect <player> clear",
                ct).ConfigureAwait(false);
            if (!clearTargets.Succeeded)
            {
                return clearTargets.Error;
            }

            return await CommandTargetResolver.ForEachAsync(
                clearTargets.Targets,
                async (target, token) =>
                {
                    WorldAdminOutcome clearRes = await _world.SubmitAdminActionAsync(
                        new WorldAdminRequest(WorldAdminActionKind.ClearStatusEffects, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                        ct: token).ConfigureAwait(false);

                    return clearRes.Status == OpStatus.Ok
                        ? CommandOutcome.Ok(CommandFeedbackCode.EffectCleared, clearRes.Arg0)
                        : WorldFailureMapper.Map(clearRes, target.Name);
                },
                ct).ConfigureAwait(false);
        }

        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            rawTarget,
            missingMeansSelf: true,
            "/effect <player> <clear|effect> [seconds] [level]",
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        string effectKey = invocation.Args[argOffset];
        float duration = 30f;
        long level = 1L;
        if (invocation.Args.Length > argOffset + 1 && (!float.TryParse(invocation.Args[argOffset + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out duration) || duration <= 0f))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[argOffset + 1], ">0");
        }

        if (invocation.Args.Length > argOffset + 2 && (!long.TryParse(invocation.Args[argOffset + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out level) || level <= 0L))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[argOffset + 2], "1..10");
        }

        string levelText = level.ToString(CultureInfo.InvariantCulture);
        return await CommandTargetResolver.ForEachAsync(
            resolved.Targets,
            async (target, token) =>
            {
                WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                    new WorldAdminRequest(WorldAdminActionKind.ApplyStatusEffect, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, StringArg0: effectKey, FloatArg0: duration, IntArg0: level),
                    ct: token).ConfigureAwait(false);

                if (res.Status == OpStatus.Invalid)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.EffectNotFound, effectKey);
                }

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.EffectApplied, res.Arg0, res.Arg1, res.Arg2, res.Arg3.Length > 0 ? res.Arg3 : levelText)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteGodAsync(CommandInvocation invocation, CancellationToken ct)
    {
        string? rawTarget = null;
        long mode = -1L;
        bool desired = true;

        if (invocation.Args.Length == 1)
        {
            if (CommandArgumentParser.TryParseToggle(invocation.Args[0], out bool parsedToggle))
            {
                mode = 1L;
                desired = parsedToggle;
            }
            else if (CommandTargetResolver.IsExplicitPlayerOrSelector(_roster, invocation.Args[0]))
            {
                rawTarget = invocation.Args[0];
            }
            else
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, invocation.Args[0]);
            }
        }
        else if (invocation.Args.Length >= 2)
        {
            if (!CommandArgumentParser.TryParseToggle(invocation.Args[1], out desired))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[1], "on|off");
            }

            rawTarget = invocation.Args[0];
            mode = 1L;
        }

        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            rawTarget,
            missingMeansSelf: true,
            "/god <player> [on|off]",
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
                    new WorldAdminRequest(WorldAdminActionKind.ToggleGodMode, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, IntArg0: mode, BoolArg: desired),
                    ct: token).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.GodModeToggled, res.Arg0, res.Flag ? CommandFeedbackTokens.On : CommandFeedbackTokens.Off)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteGameModeAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/gamemode <survival|creative> [player]");
        }

        bool creative;
        string rawMode = invocation.Args[0];
        if (string.Equals(rawMode, "creative", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(rawMode, "c", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(rawMode, "1", StringComparison.Ordinal))
        {
            creative = true;
        }
        else if (string.Equals(rawMode, "survival", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(rawMode, "s", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(rawMode, "0", StringComparison.Ordinal))
        {
            creative = false;
        }
        else
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, rawMode, "survival|creative");
        }

        string? rawTarget = invocation.Args.Length >= 2 ? invocation.Args[1] : null;
        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            rawTarget,
            missingMeansSelf: true,
            "/gamemode <survival|creative> [player]",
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
                    new WorldAdminRequest(WorldAdminActionKind.SetGameMode, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, IntArg0: creative ? 1L : 0L, BoolArg: creative),
                    ct: token).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.GameModeUpdated, res.Arg0, res.Flag ? CommandFeedbackTokens.Creative : CommandFeedbackTokens.Survival)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }
}
