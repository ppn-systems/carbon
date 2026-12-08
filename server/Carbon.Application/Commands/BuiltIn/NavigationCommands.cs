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
using Carbon.Application.Commands.Parsing;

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

    /// <summary>Creates the navigation command descriptors and handlers.</summary>
    public IReadOnlyList<ISlashCommand> CreateCommands() =>
    [
        new DelegateSlashCommand(new CommandDescriptor("locate", [], "/locate <poi|biome>", CommandPermissions.Locate), this.ExecuteLocateAsync),
        new DelegateSlashCommand(new CommandDescriptor("tp", [], "/tp [player] <x> <y> | /tp [player] <target>", CommandPermissions.Tp), this.ExecuteTpAsync),
        new DelegateSlashCommand(new CommandDescriptor("spawn", [], "/spawn [player]", CommandPermissions.Spawn), this.ExecuteSpawnAsync),
        new DelegateSlashCommand(new CommandDescriptor("zone", ["warp"], "/zone <worldId> [player]", CommandPermissions.Zone), this.ExecuteZoneAsync),
    ];

    private async Task<CommandOutcome> ExecuteLocateAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/locate <poi|biome>");
        }

        WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.LocatePoi, invocation.Caller.ConnectionId, StringArg0: invocation.Args[0]),
            ct: ct).ConfigureAwait(false);

        if (res.Status == OpStatus.Ok)
        {
            return CommandOutcome.Ok(CommandFeedbackCode.Located, res.Arg0, res.Arg1, res.Arg2, res.Arg3);
        }

        if (res.Status == OpStatus.Forbidden)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.NotAvailableInZone, invocation.Args[0]);
        }

        if (res.Status == OpStatus.NotFound)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.LocateNotFound, invocation.Args[0]);
        }

        return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[0], CommandFeedbackTokens.LocateTarget);
    }

    private Task<CommandOutcome> ExecuteTpAsync(CommandInvocation invocation, CancellationToken ct) =>
        invocation.Args.Length switch
        {
            0 => Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/tp [player] <x> <y> | /tp [player] <target>")),
            1 => this.ExecuteTpSingleArgAsync(invocation, ct),
            2 => this.ExecuteTpTwoArgsAsync(invocation, ct),
            _ => this.ExecuteTpThreeArgsAsync(invocation, ct),
        };

    private async Task<CommandOutcome> ExecuteTpSingleArgAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Caller.IsConsole)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/tp <player> <target>");
        }

        if (!TargetSelector.LooksLikeSelector(invocation.Args[0]) && CommandArgumentParser.IsKnownWorldId(_world, invocation.Args[0]))
        {
            return await this.TransferPlayerToWorldAsync(invocation.Caller.ConnectionId, invocation.Caller.CharacterName, invocation.Args[0], mapInvalidToZoneUnavailable: false, ct).ConfigureAwait(false);
        }

        CommandTargetResolver.Outcome destRes = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args[0],
            missingMeansSelf: false,
            "/tp <player> <target>",
            ct).ConfigureAwait(false);
        if (!destRes.Succeeded)
        {
            return destRes.Error;
        }

        OnlinePlayerEntry selfMover = new(invocation.Caller.ConnectionId, Guid.Empty, invocation.Caller.CharacterName);
        return await this.TeleportToAnchorAsync(invocation.Caller, selfMover, destRes.Targets[0], ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteTpTwoArgsAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (RelativeCoordinate.TryParse(invocation.Args[0], out RelativeCoordinate selfX) &&
            RelativeCoordinate.TryParse(invocation.Args[1], out RelativeCoordinate selfY))
        {
            if (invocation.Caller.IsConsole)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/tp <player> <x> <y>");
            }

            long relFlags = (selfX.IsRelative ? 1L : 0L) | (selfY.IsRelative ? 2L : 0L);
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.TeleportToCoords, invocation.Caller.ConnectionId, TargetConnectionId: invocation.Caller.ConnectionId, FloatArg0: selfX.Value, FloatArg1: selfY.Value, IntArg0: relFlags),
                ct: ct).ConfigureAwait(false);

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.Teleported, res.Arg0, res.Arg3, res.Arg1, res.Arg2)
                : WorldFailureMapper.Map(res, invocation.Caller.CharacterName);
        }

        CommandTargetResolver.Outcome moverRes = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args[0],
            missingMeansSelf: false,
            "/tp <player> <target>",
            ct).ConfigureAwait(false);
        if (!moverRes.Succeeded)
        {
            return moverRes.Error;
        }

        if (!TargetSelector.LooksLikeSelector(invocation.Args[1]) && CommandArgumentParser.IsKnownWorldId(_world, invocation.Args[1]))
        {
            return await CommandTargetResolver.ForEachAsync(
                moverRes.Targets,
                (mover, token) => this.TransferPlayerToWorldAsync(mover.ConnectionId, mover.Name, invocation.Args[1], mapInvalidToZoneUnavailable: false, token),
                ct).ConfigureAwait(false);
        }

        CommandTargetResolver.Outcome anchorRes = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args[1],
            missingMeansSelf: false,
            "/tp <player> <target>",
            ct).ConfigureAwait(false);
        if (!anchorRes.Succeeded)
        {
            return anchorRes.Error;
        }

        OnlinePlayerEntry anchor = anchorRes.Targets[0];
        return await CommandTargetResolver.ForEachAsync(
            moverRes.Targets,
            (mover, token) => this.TeleportToAnchorAsync(invocation.Caller, mover, anchor, token),
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteTpThreeArgsAsync(CommandInvocation invocation, CancellationToken ct)
    {
        CommandTargetResolver.Outcome targetsRes = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args[0],
            missingMeansSelf: false,
            "/tp <player> <x> <y>",
            ct).ConfigureAwait(false);
        if (!targetsRes.Succeeded)
        {
            return targetsRes.Error;
        }

        if (!RelativeCoordinate.TryParse(invocation.Args[1], out RelativeCoordinate x) ||
            !RelativeCoordinate.TryParse(invocation.Args[2], out RelativeCoordinate y))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/tp <player> <x> <y>");
        }

        if ((x.IsRelative || y.IsRelative) && invocation.Caller.IsConsole)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/tp <player> <x> <y>");
        }

        long flags = (x.IsRelative ? 1L : 0L) | (y.IsRelative ? 2L : 0L);
        return await CommandTargetResolver.ForEachAsync(
            targetsRes.Targets,
            async (targetPlayer, token) =>
            {
                WorldAdminOutcome moveRes = await _world.SubmitAdminActionAsync(
                    new WorldAdminRequest(WorldAdminActionKind.TeleportToCoords, invocation.Caller.ConnectionId, TargetConnectionId: targetPlayer.ConnectionId, FloatArg0: x.Value, FloatArg1: y.Value, IntArg0: flags),
                    ct: token).ConfigureAwait(false);

                return moveRes.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.Teleported, moveRes.Arg0, moveRes.Arg3, moveRes.Arg1, moveRes.Arg2)
                    : WorldFailureMapper.Map(moveRes, targetPlayer.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteSpawnAsync(CommandInvocation invocation, CancellationToken ct)
    {
        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args.Length >= 1 ? invocation.Args[0] : null,
            missingMeansSelf: true,
            "/spawn <player>",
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
                    new WorldAdminRequest(WorldAdminActionKind.TeleportToSpawn, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                    ct: token).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.Spawned, res.Arg0, res.Arg3, res.Arg1, res.Arg2)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteZoneAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/zone <worldId> [player]");
        }

        string worldId = invocation.Args[0].Trim();
        if (!CommandArgumentParser.IsKnownWorldId(_world, worldId))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.WorldNotFound, worldId);
        }

        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args.Length >= 2 ? invocation.Args[1] : null,
            missingMeansSelf: true,
            "/zone <worldId> <player>",
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        return await CommandTargetResolver.ForEachAsync(
            resolved.Targets,
            (target, token) => this.TransferPlayerToWorldAsync(target.ConnectionId, target.Name, worldId, mapInvalidToZoneUnavailable: true, token),
            ct).ConfigureAwait(false);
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

        if (mapInvalidToZoneUnavailable && outcome.Status == OpStatus.Invalid)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.NotAvailableInZone, worldId);
        }

        return CommandOutcome.Fail(CommandFeedbackCode.WorldNotFound, worldId);
    }
}
