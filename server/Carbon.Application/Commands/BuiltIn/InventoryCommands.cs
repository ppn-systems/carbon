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
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands.Resolution;

namespace Carbon.Application.Commands.BuiltIn;

/// <summary>
/// Inventory, currency, equipment, and progression slash commands
/// (<c>/give</c>, <c>/clear</c>, <c>/gold</c>, <c>/diamond</c>, <c>/repair</c>, <c>/enchant</c>, <c>/xp</c>, <c>/level</c>).
/// </summary>
public sealed class InventoryCommands
{
    private readonly IOnlinePlayerRoster _roster;
    private readonly IWorldAdminService _world;

    /// <summary>Initializes a new instance of the <see cref="InventoryCommands"/> class.</summary>
    public InventoryCommands(IOnlinePlayerRoster roster, IWorldAdminService world)
    {
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _world = world ?? throw new ArgumentNullException(nameof(world));
    }

    /// <summary>Creates the inventory and progression command descriptors and handlers.</summary>
    public IReadOnlyList<ISlashCommand> CreateCommands() =>
    [
        new DelegateSlashCommand(new CommandDescriptor("give", [], "/give [player] <item> [count]", CommandPermissions.Give), this.ExecuteGiveAsync),
        new DelegateSlashCommand(new CommandDescriptor("clear", [], "/clear [player]", CommandPermissions.Clear), this.ExecuteClearAsync),
        new DelegateSlashCommand(new CommandDescriptor("gold", [], "/gold [player] <amount>", CommandPermissions.Gold), this.ExecuteGoldAsync),
        new DelegateSlashCommand(new CommandDescriptor("diamond", [], "/diamond [player] <amount>", CommandPermissions.Diamond), this.ExecuteDiamondAsync),
        new DelegateSlashCommand(new CommandDescriptor("repair", [], "/repair [player]", CommandPermissions.Repair), this.ExecuteRepairAsync),
        new DelegateSlashCommand(new CommandDescriptor("enchant", [], "/enchant [player] <enchant> [rank]", CommandPermissions.Enchant), this.ExecuteEnchantAsync),
        new DelegateSlashCommand(new CommandDescriptor("xp", [], "/xp [player] <amount>", CommandPermissions.Xp), this.ExecuteXpAsync),
        new DelegateSlashCommand(new CommandDescriptor("level", [], "/level [player] <level>", CommandPermissions.Level), this.ExecuteLevelAsync),
    ];

    private async Task<CommandOutcome> ExecuteGiveAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length == 0)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/give [player] <item> [count]");
        }

        string? rawTarget = null;
        string itemToken;
        long count = 1L;

        if (invocation.Args.Length == 1)
        {
            itemToken = invocation.Args[0];
        }
        else if (invocation.Args.Length == 2)
        {
            if (long.TryParse(invocation.Args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedCount))
            {
                if (parsedCount <= 0L)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[1], "1..9999");
                }

                itemToken = invocation.Args[0];
                count = parsedCount;
            }
            else if (CommandTargetResolver.IsExplicitPlayerOrSelector(_roster, invocation.Args[0]))
            {
                rawTarget = invocation.Args[0];
                itemToken = invocation.Args[1];
            }
            else
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, invocation.Args[0]);
            }
        }
        else
        {
            if (!long.TryParse(invocation.Args[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count <= 0L)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[2], "1..9999");
            }

            rawTarget = invocation.Args[0];
            itemToken = invocation.Args[1];
        }

        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            rawTarget,
            missingMeansSelf: true,
            "/give <player> <item> [count]",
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
                    new WorldAdminRequest(WorldAdminActionKind.GiveItem, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, StringArg0: itemToken, IntArg0: count),
                    ct: token).ConfigureAwait(false);

                if (res.Status == OpStatus.Invalid)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.ItemNotFound, itemToken);
                }

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.ItemGiven, res.Arg0, res.Arg1, res.Arg2)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteClearAsync(CommandInvocation invocation, CancellationToken ct)
    {
        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args.Length >= 1 ? invocation.Args[0] : null,
            missingMeansSelf: true,
            "/clear <player>",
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
                    new WorldAdminRequest(WorldAdminActionKind.ClearInventory, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                    ct: token).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.InventoryCleared, res.Arg0, res.Arg1)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private Task<CommandOutcome> ExecuteGoldAsync(CommandInvocation invocation, CancellationToken ct) =>
        this.ExecuteCurrencyAsync(invocation, WorldAdminActionKind.ModifyGold, CommandFeedbackTokens.Gold, "/gold [player] <amount>", ct);

    private Task<CommandOutcome> ExecuteDiamondAsync(CommandInvocation invocation, CancellationToken ct) =>
        this.ExecuteCurrencyAsync(invocation, WorldAdminActionKind.ModifyDiamond, CommandFeedbackTokens.Diamond, "/diamond [player] <amount>", ct);

    private async Task<CommandOutcome> ExecuteCurrencyAsync(
        CommandInvocation invocation,
        WorldAdminActionKind actionKind,
        string currencyKey,
        string syntax,
        CancellationToken ct)
    {
        if (invocation.Args.Length == 0 || invocation.Args.Length > 2)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, syntax);
        }

        string? rawTarget = invocation.Args.Length == 1 ? null : invocation.Args[0];
        string rawAmount = invocation.Args.Length == 1 ? invocation.Args[0] : invocation.Args[1];

        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            rawTarget,
            missingMeansSelf: true,
            syntax,
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        if (!long.TryParse(rawAmount, NumberStyles.Integer, CultureInfo.InvariantCulture, out long amount))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, rawAmount, CommandFeedbackTokens.WholeNumber);
        }

        return await CommandTargetResolver.ForEachAsync(
            resolved.Targets,
            async (target, token) =>
            {
                WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                    new WorldAdminRequest(actionKind, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, IntArg0: amount),
                    ct: token).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.CurrencyUpdated, res.Arg0, currencyKey, res.Arg1, res.Arg2)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteRepairAsync(CommandInvocation invocation, CancellationToken ct)
    {
        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            invocation.Args.Length >= 1 ? invocation.Args[0] : null,
            missingMeansSelf: true,
            "/repair <player>",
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
                    new WorldAdminRequest(WorldAdminActionKind.RepairAll, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                    ct: token).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.EquipmentRepaired, res.Arg0, res.Arg1)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteEnchantAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length == 0)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/enchant [player] <enchant> [rank]");
        }

        string? rawTarget = null;
        string enchantToken;
        long rank = 0L;

        if (invocation.Args.Length == 1)
        {
            enchantToken = invocation.Args[0];
        }
        else if (invocation.Args.Length == 2)
        {
            if (long.TryParse(invocation.Args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedRank))
            {
                enchantToken = invocation.Args[0];
                rank = parsedRank;
            }
            else if (CommandTargetResolver.IsExplicitPlayerOrSelector(_roster, invocation.Args[0]))
            {
                rawTarget = invocation.Args[0];
                enchantToken = invocation.Args[1];
            }
            else
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, invocation.Args[0]);
            }
        }
        else
        {
            if (!long.TryParse(invocation.Args[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out rank) || rank <= 0L)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, invocation.Args[2], "1..5");
            }

            rawTarget = invocation.Args[0];
            enchantToken = invocation.Args[1];
        }

        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            rawTarget,
            missingMeansSelf: true,
            "/enchant <player> <enchant> [rank]",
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
                    new WorldAdminRequest(WorldAdminActionKind.EnchantHeldItem, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, StringArg0: enchantToken, IntArg0: rank),
                    ct: token).ConfigureAwait(false);

                if (res.Status == OpStatus.Invalid)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.EnchantNotFound, enchantToken);
                }

                if (res.Status == OpStatus.Forbidden)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, enchantToken, CommandFeedbackTokens.Valid);
                }

                if (res.Status == OpStatus.Conflict)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.EmptyActiveSlot);
                }

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.ItemEnchanted, target.Name, res.Arg0, res.Arg1)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteXpAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length == 0 || invocation.Args.Length > 2)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/xp [player] <amount>");
        }

        string? rawTarget = invocation.Args.Length == 1 ? null : invocation.Args[0];
        string rawAmount = invocation.Args.Length == 1 ? invocation.Args[0] : invocation.Args[1];

        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            rawTarget,
            missingMeansSelf: true,
            "/xp <player> <amount>",
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        if (!long.TryParse(rawAmount, NumberStyles.Integer, CultureInfo.InvariantCulture, out long xp) || xp <= 0L)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, rawAmount, ">0");
        }

        return await CommandTargetResolver.ForEachAsync(
            resolved.Targets,
            async (target, token) =>
            {
                WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                    new WorldAdminRequest(WorldAdminActionKind.AddExperience, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, IntArg0: xp),
                    ct: token).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.XpGranted, res.Arg1, res.Arg0, res.Arg2)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }

    private async Task<CommandOutcome> ExecuteLevelAsync(CommandInvocation invocation, CancellationToken ct)
    {
        if (invocation.Args.Length == 0 || invocation.Args.Length > 2)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/level [player] <level>");
        }

        string? rawTarget = invocation.Args.Length == 1 ? null : invocation.Args[0];
        string rawLevel = invocation.Args.Length == 1 ? invocation.Args[0] : invocation.Args[1];

        CommandTargetResolver.Outcome resolved = await CommandTargetResolver.ResolvePlayersAsync(
            invocation.Caller,
            _roster,
            _world,
            rawTarget,
            missingMeansSelf: true,
            "/level <player> <level>",
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        if (!long.TryParse(rawLevel, NumberStyles.Integer, CultureInfo.InvariantCulture, out long level) || level < 1L)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, rawLevel, ">=1");
        }

        return await CommandTargetResolver.ForEachAsync(
            resolved.Targets,
            async (target, token) =>
            {
                WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                    new WorldAdminRequest(WorldAdminActionKind.SetLevel, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, IntArg0: level),
                    ct: token).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.LevelSet, res.Arg0, res.Arg1)
                    : WorldFailureMapper.Map(res, target.Name);
            },
            ct).ConfigureAwait(false);
    }
}
