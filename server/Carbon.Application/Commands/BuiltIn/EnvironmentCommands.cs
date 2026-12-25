// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World;
using Carbon.Application.Commands.Binding;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Commands;
using Carbon.Maps.Worlds;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands.Parsing;
using Carbon.Application.Commands.Resolution;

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
    private const string Query = "query";

    /// <summary>Initializes a new instance of the <see cref="EnvironmentCommands"/> class.</summary>
    public EnvironmentCommands(ICommandAuthorization authorization, IWorldAdminService world, IWorldInventoryService seasons)
    {
        _authorization = authorization ?? throw new ArgumentNullException(nameof(authorization));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _seasons = seasons ?? throw new ArgumentNullException(nameof(seasons));
    }

    /// <summary>Creates the environment commands.</summary>
    internal IReadOnlyList<ISlashCommand> CreateCommands(CommandBinder binder) =>
    [
        new BuiltInSlashCommand(binder, "time", CommandPermissions.TimeQuery, TimeGrammar(), this.ExecuteTimeAsync,
            subcommands: new SubcommandPermission(_authorization, TimePermissionOf)),
        new BuiltInSlashCommand(binder, "weather", CommandPermissions.Weather, new CommandGrammar(
            [CommandParameter.Required("weather", CommandArgumentKind.None, ArgumentReaders.Weather) with { Words = WorldEnvironmentParser.WeatherWords }]),
            this.ExecuteWeatherAsync),
        new BuiltInSlashCommand(binder, "moon", CommandPermissions.TimeQuery, new CommandGrammar(
            [CommandParameter.Optional("phase", CommandArgumentKind.None, ArgumentReaders.Moon) with { Words = MoonPhaseWords.Offered }]),
            this.ExecuteMoonAsync,
            subcommands: new SubcommandPermission(_authorization, MoonPermissionOf)),
        new BuiltInSlashCommand(binder, "season", CommandPermissions.Weather, new CommandGrammar(
            [CommandParameter.Required("season", CommandArgumentKind.None, ArgumentReaders.Season) with { Words = SeasonWords.Offered }]),
            this.ExecuteSeasonAsync),
        new BuiltInSlashCommand(binder, "event", CommandPermissions.Weather, new CommandGrammar(
            [CommandParameter.Required("event", CommandArgumentKind.None, ArgumentReaders.NightEvent) with { Words = WorldEnvironmentParser.NightEventWords }]),
            this.ExecuteEventAsync),
    ];

    private static CommandGrammar TimeGrammar() => new(
        [CommandParameter.Keyword("action", Query, optional: true)],
        [
            CommandParameter.Keyword("action", "set"),
            CommandParameter.Required("time", CommandArgumentKind.Number, ArgumentReaders.Hour) with { Words = TimeOfDayWords.Offered },
        ],
        [CommandParameter.Keyword("action", "add"), CommandParameter.Required("ticks", CommandArgumentKind.Number, ArgumentReaders.Ticks)],
        [
            CommandParameter.Keyword("action", "freeze"),
            CommandParameter.Optional("value", CommandArgumentKind.None, ArgumentReaders.Toggle) with { Words = SwitchWords.Offered },
        ]);

    private static (string Node, string Label)? TimePermissionOf(string word) => word.ToLowerInvariant() switch
    {
        "set" => (CommandPermissions.TimeSet, "time set"),
        "add" => (CommandPermissions.TimeAdd, "time add"),
        "freeze" => (CommandPermissions.TimeFreeze, "time freeze"),
        _ => null,
    };

    private static (string Node, string Label)? MoonPermissionOf(string word) =>
        string.Equals(word, Query, StringComparison.OrdinalIgnoreCase) ? null : (CommandPermissions.TimeSet, "moon");

    private static string FormatHourClock(string rawHour)
    {
        if (!float.TryParse(rawHour, NumberStyles.Float, CultureInfo.InvariantCulture, out float hour))
        {
            return rawHour;
        }

        float normalized = ((hour % 24f) + 24f) % 24f;
        int wholeHour = (int)MathF.Floor(normalized);
        int mins = (int)MathF.Floor((normalized - wholeHour) * 60f);
        return string.Create(CultureInfo.InvariantCulture, $"{wholeHour:00}:{mins:00}");
    }

    // The console stands in no world; the default one is Skyhaven, where time and weather show nothing.
    private ValueTask<WorldAdminOutcome> SubmitAsync(CommandCaller caller, WorldAdminRequest request, CancellationToken ct) =>
        _world.SubmitAdminActionAsync(
            request,
            caller.IsConsole && HostedWorlds.Contains(_world, Overworld) ? Overworld : null,
            ct);

    private async Task<CommandOutcome> ExecuteTimeAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        switch (arguments.Word("action")?.ToLowerInvariant())
        {
            case "set":
                {
                    WorldAdminOutcome res = await this.SubmitAsync(
                        invocation.Caller,
                        new WorldAdminRequest(WorldAdminActionKind.SetTime, invocation.Caller.ConnectionId, FloatArg0: arguments.ValueOr("time", 0f)),
                        ct).ConfigureAwait(false);
                    return CommandOutcome.Ok(CommandFeedbackCode.TimeSet, FormatHourClock(res.Arg0));
                }

            case "add":
                {
                    WorldAdminOutcome res = await this.SubmitAsync(
                        invocation.Caller,
                        new WorldAdminRequest(WorldAdminActionKind.AddTime, invocation.Caller.ConnectionId, IntArg0: arguments.ValueOr("ticks", 0L)),
                        ct).ConfigureAwait(false);
                    return CommandOutcome.Ok(CommandFeedbackCode.TimeSet, FormatHourClock(res.Arg0));
                }

            case "freeze":
                {
                    WorldAdminOutcome res = await this.SubmitAsync(
                        invocation.Caller,
                        new WorldAdminRequest(WorldAdminActionKind.FreezeTime, invocation.Caller.ConnectionId, BoolArg: arguments.ValueOr("value", true)),
                        ct).ConfigureAwait(false);
                    return CommandOutcome.Ok(
                        CommandFeedbackCode.TimeFrozen,
                        res.Flag ? CommandFeedbackTokens.Frozen : CommandFeedbackTokens.Running);
                }

            default:
                {
                    WorldAdminOutcome res = await this.SubmitAsync(
                        invocation.Caller,
                        new WorldAdminRequest(WorldAdminActionKind.QueryTime, invocation.Caller.ConnectionId),
                        ct).ConfigureAwait(false);
                    return CommandOutcome.Ok(
                        CommandFeedbackCode.TimeQuery,
                        FormatHourClock(res.Arg0),
                        res.Arg0,
                        res.Flag ? CommandFeedbackTokens.Frozen : CommandFeedbackTokens.Running);
                }
        }
    }

    private async Task<CommandOutcome> ExecuteWeatherAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        WorldAdminOutcome res = await this.SubmitAsync(
            invocation.Caller,
            new WorldAdminRequest(WorldAdminActionKind.SetWeather, invocation.Caller.ConnectionId, Weather: arguments.ValueOr("weather", WeatherKind.Clear)),
            ct).ConfigureAwait(false);

        return CommandOutcome.Ok(CommandFeedbackCode.WeatherSet, res.Arg0, "0");
    }

    private async Task<CommandOutcome> ExecuteMoonAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        MoonRequest request = arguments.ValueOr("phase", new MoonRequest(IsQuery: true, Phase: 0));
        if (request.IsQuery)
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

        WorldAdminOutcome res = await this.SubmitAsync(
            invocation.Caller,
            new WorldAdminRequest(WorldAdminActionKind.SetMoon, invocation.Caller.ConnectionId, IntArg0: request.Phase),
            ct).ConfigureAwait(false);

        return CommandOutcome.Ok(
            CommandFeedbackCode.MoonSet,
            res.Arg0,
            res.Flag ? CommandFeedbackTokens.Manual : CommandFeedbackTokens.Auto);
    }

    // ADR-109 D6: switches an event on or off for testing; "auto" follows the calendar again.
    private async Task<CommandOutcome> ExecuteSeasonAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        SeasonSwitch request = arguments.ValueOr("season", default(SeasonSwitch));
        WorldMutationOutcome outcome = await _seasons.SubmitSeasonSwitchAsync(invocation.Caller.ConnectionId, request.Forced).ConfigureAwait(false);
        return outcome.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.SeasonSet, arguments.Word("season")!.ToLowerInvariant())
            : CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, "season");
    }

    private async Task<CommandOutcome> ExecuteEventAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        WorldAdminOutcome res = await this.SubmitAsync(
            invocation.Caller,
            new WorldAdminRequest(WorldAdminActionKind.SetNightEvent, invocation.Caller.ConnectionId, IntArg0: (long)arguments.ValueOr("event", NightEventKind.None)),
            ct).ConfigureAwait(false);

        return CommandOutcome.Ok(CommandFeedbackCode.NightEventUpdated, res.Arg0, res.Arg1);
    }
}
