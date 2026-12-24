// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Economy.Seasons;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands.Parsing;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// World time and weather slash commands (<c>/time</c>, <c>/weather</c>).
/// </summary>
public sealed class EnvironmentCommands
{
    private readonly ICommandAuthorization _authorization;
    private readonly IWorldAdminService _world;
    private readonly IWorldInventoryService _seasons;

    private const string Overworld = "overworld";
    private const string SeasonUsage = "/season <tet|hung_kings|mid_autumn|halloween|christmas|off|auto>";

    /// <summary>Initializes a new instance of the <see cref="EnvironmentCommands"/> class.</summary>
    public EnvironmentCommands(ICommandAuthorization authorization, IWorldAdminService world, IWorldInventoryService seasons)
    {
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _seasons = seasons ?? throw new ArgumentNullException(nameof(seasons));
    }

    /// <summary>Creates the environment command descriptors and handlers.</summary>
    public IReadOnlyList<ISlashCommand> CreateCommands() =>
    [
        new DelegateSlashCommand(new CommandDescriptor("time", [], "/time <query|set|add|freeze> [value]", CommandPermissions.TimeQuery), this.ExecuteTimeAsync),
        new DelegateSlashCommand(new CommandDescriptor("weather", [], "/weather <clear|rain|thunder>", CommandPermissions.Weather), this.ExecuteWeatherAsync),
        new DelegateSlashCommand(new CommandDescriptor("moon", [], "/moon [query|<phase>|auto]", CommandPermissions.TimeQuery), this.ExecuteMoonAsync),
        new DelegateSlashCommand(new CommandDescriptor("season", [], SeasonUsage, CommandPermissions.Weather), this.ExecuteSeasonAsync),
        new DelegateSlashCommand(new CommandDescriptor("event", [], "/event <bloodmoon|clear>", CommandPermissions.Weather), this.ExecuteEventAsync),
    ];

    // The console stands in no world; the default one is Skyhaven, where time and weather show nothing.
    private ValueTask<WorldAdminOutcome> SubmitAsync(CommandCaller caller, WorldAdminRequest request, CancellationToken ct) =>
        _world.SubmitAdminActionAsync(
            request,
            caller.IsConsole && CommandArgumentParser.IsKnownWorldId(_world, Overworld) ? Overworld : null,
            ct);

    private async Task<CommandOutcome> ExecuteTimeAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length == 0 || string.Equals(invocation.Args[0], "query", StringComparison.OrdinalIgnoreCase))
        {
            WorldAdminOutcome queryRes = await this.SubmitAsync(
                invocation.Caller,
                new WorldAdminRequest(WorldAdminActionKind.QueryTime, invocation.Caller.ConnectionId),
                ct).ConfigureAwait(false);
            string hhMm = CommandArgumentParser.FormatHourClock(queryRes.Arg0);
            return CommandOutcome.Ok(
                CommandFeedbackCode.TimeQuery,
                hhMm,
                queryRes.Arg0,
                queryRes.Flag ? CommandFeedbackTokens.Frozen : CommandFeedbackTokens.Running);
        }

        string sub = invocation.Args[0].ToLowerInvariant();
        if (sub == "set")
        {
            if (!_authorization.CanExecute(invocation.Caller, CommandPermissions.TimeSet))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, "time set");
            }

            if (invocation.Args.Length < 2 || !CommandArgumentParser.TryParseHour(invocation.Args[1], out float targetHour))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/time set <day|noon|sunset|night|midnight|0..24>");
            }

            WorldAdminOutcome res = await this.SubmitAsync(
                invocation.Caller,
                new WorldAdminRequest(WorldAdminActionKind.SetTime, invocation.Caller.ConnectionId, FloatArg0: targetHour),
                ct).ConfigureAwait(false);

            return CommandOutcome.Ok(CommandFeedbackCode.TimeSet, CommandArgumentParser.FormatHourClock(res.Arg0));
        }

        if (sub == "add")
        {
            if (!_authorization.CanExecute(invocation.Caller, CommandPermissions.TimeAdd))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, "time add");
            }

            if (invocation.Args.Length < 2 || !long.TryParse(invocation.Args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/time add <ticks>");
            }

            WorldAdminOutcome res = await this.SubmitAsync(
                invocation.Caller,
                new WorldAdminRequest(WorldAdminActionKind.AddTime, invocation.Caller.ConnectionId, IntArg0: ticks),
                ct).ConfigureAwait(false);

            return CommandOutcome.Ok(CommandFeedbackCode.TimeSet, CommandArgumentParser.FormatHourClock(res.Arg0));
        }

        if (sub == "freeze")
        {
            if (!_authorization.CanExecute(invocation.Caller, CommandPermissions.TimeFreeze))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, "time freeze");
            }

            bool freeze = true;
            if (invocation.Args.Length >= 2 && !CommandArgumentParser.TryParseToggle(invocation.Args[1], out freeze))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[1], "on|off");
            }

            WorldAdminOutcome res = await this.SubmitAsync(
                invocation.Caller,
                new WorldAdminRequest(WorldAdminActionKind.FreezeTime, invocation.Caller.ConnectionId, BoolArg: freeze),
                ct).ConfigureAwait(false);

            return CommandOutcome.Ok(
                CommandFeedbackCode.TimeFrozen,
                res.Flag ? CommandFeedbackTokens.Frozen : CommandFeedbackTokens.Running);
        }

        return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/time <query|set|add|freeze> [value]");
    }

    private async Task<CommandOutcome> ExecuteWeatherAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/weather <clear|rain|thunder>");
        }

        if (!CommandArgumentParser.TryParseWeather(invocation.Args[0], out WeatherKind weather))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[0], "clear|rain|thunder");
        }

        WorldAdminOutcome res = await this.SubmitAsync(
            invocation.Caller,
            new WorldAdminRequest(WorldAdminActionKind.SetWeather, invocation.Caller.ConnectionId, Weather: weather),
            ct).ConfigureAwait(false);

        return CommandOutcome.Ok(CommandFeedbackCode.WeatherSet, res.Arg0, "0");
    }

    private async Task<CommandOutcome> ExecuteMoonAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length == 0 || string.Equals(invocation.Args[0], "query", StringComparison.OrdinalIgnoreCase))
        {
            WorldAdminOutcome queryRes = await this.SubmitAsync(
                invocation.Caller,
                new WorldAdminRequest(WorldAdminActionKind.QueryMoon, invocation.Caller.ConnectionId),
                ct).ConfigureAwait(false);
            return CommandOutcome.Ok(
                CommandFeedbackCode.MoonQuery,
                queryRes.Arg0,
                queryRes.Arg1,
                queryRes.Flag ? CommandFeedbackTokens.Manual : CommandFeedbackTokens.Auto);
        }

        if (!_authorization.CanExecute(invocation.Caller, CommandPermissions.TimeSet))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, "moon");
        }

        if (!CommandArgumentParser.TryParseMoonPhase(invocation.Args[0], out byte phaseOrAuto))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[0], CommandFeedbackTokens.Valid);
        }

        WorldAdminOutcome res = await this.SubmitAsync(
            invocation.Caller,
            new WorldAdminRequest(WorldAdminActionKind.SetMoon, invocation.Caller.ConnectionId, IntArg0: phaseOrAuto),
            ct).ConfigureAwait(false);

        return CommandOutcome.Ok(
            CommandFeedbackCode.MoonSet,
            res.Arg0,
            res.Flag ? CommandFeedbackTokens.Manual : CommandFeedbackTokens.Auto);
    }

    // ADR-109 D6: switches an event on or off for testing; "auto" follows the calendar again.
    private async Task<CommandOutcome> ExecuteSeasonAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length != 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, SeasonUsage);
        }

        SeasonKind? forced = null;
        string word = invocation.Args[0];
        if (!string.Equals(word, "auto", StringComparison.OrdinalIgnoreCase))
        {
            if (!SeasonCodes.TryParse(string.Equals(word, "off", StringComparison.OrdinalIgnoreCase) ? "none" : word, out SeasonKind season))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, word, CommandFeedbackTokens.Valid);
            }

            forced = season;
        }

        WorldMutationOutcome outcome = await _seasons.SubmitSeasonSwitchAsync(invocation.Caller.ConnectionId, forced).ConfigureAwait(false);
        return outcome.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.SeasonSet, word.ToLowerInvariant())
            : CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, "season");
    }

    private async Task<CommandOutcome> ExecuteEventAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/event <bloodmoon|clear>");
        }

        if (!CommandArgumentParser.TryParseNightEvent(invocation.Args[0], out NightEventKind kind))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[0], CommandFeedbackTokens.Valid);
        }

        WorldAdminOutcome res = await this.SubmitAsync(
            invocation.Caller,
            new WorldAdminRequest(WorldAdminActionKind.SetNightEvent, invocation.Caller.ConnectionId, IntArg0: (long)kind),
            ct).ConfigureAwait(false);

        return CommandOutcome.Ok(CommandFeedbackCode.NightEventUpdated, res.Arg0, res.Arg1);
    }
}
