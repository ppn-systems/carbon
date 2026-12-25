// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World;
using Carbon.Application.Commands.Selectors;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands.Resolution;
using Carbon.Application.Commands.Binding;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// Spatial navigation and cross-world transport commands (<c>/tp</c>, <c>/spawn</c>, <c>/zone</c>, <c>/locate</c>).
/// </summary>
public sealed class NavigationCommands
{
    private readonly IOnlinePlayerRoster _roster;
    private readonly IWorldAdminService _world;
    private readonly IWorldZoneTransferService? _zoneTransfer;
    private readonly float _tileSize;

    /// <summary>Initializes a new instance of the <see cref="NavigationCommands"/> class.</summary>
    public NavigationCommands(
        IOnlinePlayerRoster roster,
        IWorldAdminService world,
        IWorldZoneTransferService? zoneTransfer = null,
        float tileSize = 32f)
    {
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _zoneTransfer = zoneTransfer;
        _tileSize = tileSize > 0f ? tileSize : 32f;
    }

    /// <summary>Creates the navigation commands.</summary>
    internal IReadOnlyList<ISlashCommand> CreateCommands(CommandBinder binder) =>
    [
        new BuiltInSlashCommand(binder, "locate", CommandPermissions.Locate, new CommandGrammar(
            [CommandParameter.Required("place", CommandArgumentKind.Place)]), this.ExecuteLocateAsync),
        new BuiltInSlashCommand(binder, "tp", CommandPermissions.Tp, TpGrammar(), this.ExecuteTpAsync),
        new BuiltInSlashCommand(binder, "spawn", CommandPermissions.Spawn, new CommandGrammar([CommandParameter.Self()]), this.ExecuteSpawnAsync),
        new BuiltInSlashCommand(binder, "zone", CommandPermissions.Zone, new CommandGrammar(
            [CommandParameter.Required("worldId", CommandArgumentKind.World), CommandParameter.Self()]),
            this.ExecuteZoneAsync, aliases: ["warp"]),
    ];

    private static CommandGrammar TpGrammar() => new(
        [
            CommandParameter.Self(),
            CommandParameter.Required("x", CommandArgumentKind.Coordinate, ArgumentReaders.Coordinate),
            CommandParameter.Required("y", CommandArgumentKind.Coordinate, ArgumentReaders.Coordinate),
        ],
        [CommandParameter.Self(), CommandParameter.Required("target", CommandArgumentKind.Destination)]);

    private async Task<CommandOutcome> ExecuteLocateAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        string place = arguments.Word("place")!;
        WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.LocatePoi, invocation.Caller.ConnectionId, StringArg0: place),
            ct: ct).ConfigureAwait(false);

        if (res.Status == OpStatus.Ok)
        {
            return CommandOutcome.Ok(CommandFeedbackCode.Located, res.Arg0, res.Arg1, res.Arg2, res.Arg3);
        }

        if (res.Status == OpStatus.Forbidden)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.NotAvailableInZone, place);
        }

        if (res.Status == OpStatus.NotFound)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.LocateNotFound, place);
        }

        return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, place, CommandFeedbackTokens.LocateTarget);
    }

    private Task<CommandOutcome> ExecuteTpAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        arguments.Word("target") is { } target
            ? this.TeleportToDestinationAsync(invocation, arguments, target, ct)
            : this.TeleportToPointAsync(invocation, arguments, ct);

    private async Task<CommandOutcome> TeleportToPointAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        RelativeCoordinate x = arguments.ValueOr("x", default(RelativeCoordinate));
        RelativeCoordinate y = arguments.ValueOr("y", default(RelativeCoordinate));
        long flags = (x.IsRelative ? 1L : 0L) | (y.IsRelative ? 2L : 0L);

        async Task<CommandOutcome> Move(ulong connectionId, string name, CancellationToken token)
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.TeleportToCoords, invocation.Caller.ConnectionId, TargetConnectionId: connectionId, FloatArg0: x.Value, FloatArg1: y.Value, IntArg0: flags),
                ct: token).ConfigureAwait(false);

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.Teleported, res.Arg0, res.Arg3, res.Arg1, res.Arg2)
                : WorldFailureMapper.Map(res, name);
        }

        if (!arguments.Has("player"))
        {
            return await Move(invocation.Caller.ConnectionId, invocation.Caller.CharacterName, ct).ConfigureAwait(false);
        }

        CommandTargetResolver.Outcome movers = await this.ResolveAsync(invocation, arguments, arguments.Word("player")!, ct).ConfigureAwait(false);
        return movers.Succeeded
            ? await CommandTargetResolver.ForEachAsync(
                movers.Targets, (mover, token) => Move(mover.ConnectionId, mover.Name, token), ct).ConfigureAwait(false)
            : movers.Error;
    }

    private async Task<CommandOutcome> TeleportToDestinationAsync(
        CommandInvocation invocation,
        CommandArguments arguments,
        string destination,
        CancellationToken ct)
    {
        bool isWorld = !TargetSelector.LooksLikeSelector(destination) && HostedWorlds.Contains(_world, destination);
        string? player = arguments.Word("player");
        CommandCaller caller = invocation.Caller;
        if (player is null && isWorld)
        {
            return await this.TransferPlayerToWorldAsync(caller.ConnectionId, caller.CharacterName, destination, mapInvalidToZoneUnavailable: false, ct).ConfigureAwait(false);
        }

        OnlinePlayerEntry[] movers = [new(caller.ConnectionId, Guid.Empty, caller.CharacterName)];
        if (player is not null)
        {
            CommandTargetResolver.Outcome resolved = await this.ResolveAsync(invocation, arguments, player, ct).ConfigureAwait(false);
            if (!resolved.Succeeded)
            {
                return resolved.Error;
            }

            movers = resolved.Targets;
        }

        if (isWorld)
        {
            return await CommandTargetResolver.ForEachAsync(
                movers,
                (mover, token) => this.TransferPlayerToWorldAsync(mover.ConnectionId, mover.Name, destination, mapInvalidToZoneUnavailable: false, token),
                ct).ConfigureAwait(false);
        }

        CommandTargetResolver.Outcome anchors = await this.ResolveAsync(invocation, arguments, destination, ct).ConfigureAwait(false);
        if (!anchors.Succeeded)
        {
            return anchors.Error;
        }

        OnlinePlayerEntry anchor = anchors.Targets[0];
        return await CommandTargetResolver.ForEachAsync(
            movers,
            (mover, token) => this.TeleportToAnchorAsync(invocation.Caller, mover, anchor, token),
            ct).ConfigureAwait(false);
    }

    private Task<CommandTargetResolver.Outcome> ResolveAsync(
        CommandInvocation invocation,
        CommandArguments arguments,
        string query,
        CancellationToken ct) =>
        CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller, _roster, _world, query, missingMeansSelf: false, arguments.ConsoleUsage, ct);

    private Task<CommandOutcome> ExecuteSpawnAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.TeleportToSpawn, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                ct: token).ConfigureAwait(false);

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.Spawned, res.Arg0, res.Arg3, res.Arg1, res.Arg2)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct);

    private Task<CommandOutcome> ExecuteZoneAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        string worldId = arguments.Word("worldId")!.Trim();
        if (!HostedWorlds.Contains(_world, worldId))
        {
            return Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.WorldNotFound, worldId));
        }

        return CommandTargetResolver.ForTargetsAsync(
            invocation.Caller,
            _roster,
            _world,
            arguments,
            (target, token) => this.TransferPlayerToWorldAsync(target.ConnectionId, target.Name, worldId, mapInvalidToZoneUnavailable: true, token),
            ct);
    }

    private async Task<CommandOutcome> TeleportToAnchorAsync(
        CommandCaller caller,
        OnlinePlayerEntry mover,
        OnlinePlayerEntry anchor,
        CancellationToken ct)
    {
        WorldAdminOutcome tpRes = await _world.SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.TeleportToPlayer, caller.ConnectionId, TargetConnectionId: mover.ConnectionId, IntArg0: (long)anchor.ConnectionId),
            ct: ct).ConfigureAwait(false);

        if (tpRes.Status == OpStatus.Ok)
        {
            return CommandOutcome.Ok(CommandFeedbackCode.Teleported, tpRes.Arg0, tpRes.Arg3, tpRes.Arg1, tpRes.Arg2);
        }

        if (tpRes.Status == OpStatus.NotFound && mover.ConnectionId != anchor.ConnectionId && _zoneTransfer is not null)
        {
            WorldAdminOutcome anchorPos = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.QueryPosition, caller.ConnectionId, TargetConnectionId: anchor.ConnectionId),
                ct: ct).ConfigureAwait(false);

            if (anchorPos.Status == OpStatus.Ok &&
                !string.IsNullOrWhiteSpace(anchorPos.Arg1) &&
                int.TryParse(anchorPos.Arg2, NumberStyles.Integer, CultureInfo.InvariantCulture, out int tx) &&
                int.TryParse(anchorPos.Arg3, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ty))
            {
                Vector2 destWorldPos = new((tx + 0.5f) * _tileSize, (ty + 0.5f) * _tileSize);
                WorldTransferOutcome xfer = await _zoneTransfer.SubmitAdminWorldTransferAsync(mover.ConnectionId, anchorPos.Arg1, destWorldPos, ct).ConfigureAwait(false);
                if (xfer.Status == OpStatus.Ok)
                {
                    return CommandOutcome.Ok(CommandFeedbackCode.Teleported, mover.Name, xfer.WorldId, anchorPos.Arg2, anchorPos.Arg3);
                }

                if (xfer.Refusal != JourneyRefusal.None)
                {
                    return Refused(mover.Name, xfer.Refusal);
                }
            }
        }

        return WorldFailureMapper.Map(tpRes, mover.Name);
    }

    private async Task<CommandOutcome> TransferPlayerToWorldAsync(
        ulong connectionId,
        string playerName,
        string worldId,
        bool mapInvalidToZoneUnavailable,
        CancellationToken ct)
    {
        if (_zoneTransfer is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.WorldNotFound, worldId);
        }

        WorldTransferOutcome outcome = await _zoneTransfer.SubmitAdminWorldTransferAsync(connectionId, worldId, ct: ct).ConfigureAwait(false);
        if (outcome.Status == OpStatus.Ok)
        {
            return CommandOutcome.Ok(CommandFeedbackCode.ZoneTransferred, playerName, outcome.WorldId);
        }

        if (outcome.Refusal != JourneyRefusal.None)
        {
            return Refused(playerName, outcome.Refusal);
        }

        if (mapInvalidToZoneUnavailable && outcome.Status == OpStatus.Invalid)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.NotAvailableInZone, worldId);
        }

        return CommandOutcome.Fail(CommandFeedbackCode.WorldNotFound, worldId);
    }

    private static CommandOutcome Refused(string playerName, JourneyRefusal refusal) =>
        CommandOutcome.Fail(CommandFeedbackCode.JourneyRefused, playerName, refusal switch
        {
            JourneyRefusal.Tower => CommandFeedbackTokens.JourneyTower,
            JourneyRefusal.Rift => CommandFeedbackTokens.JourneyRift,
            JourneyRefusal.War => CommandFeedbackTokens.JourneyWar,
            JourneyRefusal.None => throw new ArgumentOutOfRangeException(nameof(refusal)),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal)),
        });
}
