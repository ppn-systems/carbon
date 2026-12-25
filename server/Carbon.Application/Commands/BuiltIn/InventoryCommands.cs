// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Application.Commands.Binding;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Commands;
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

    /// <summary>Creates the inventory and progression commands.</summary>
    internal IReadOnlyList<ISlashCommand> CreateCommands(CommandBinder binder) =>
    [
        new BuiltInSlashCommand(binder, "give", CommandPermissions.Give, new CommandGrammar(
            [
                CommandParameter.Self(),
                CommandParameter.Required("item", CommandArgumentKind.Item),
                CommandParameter.Optional("count", CommandArgumentKind.Number, ArgumentReaders.Whole(1L, "1..9999")),
            ]), this.ExecuteGiveAsync),
        new BuiltInSlashCommand(binder, "clear", CommandPermissions.Clear, new CommandGrammar([CommandParameter.Self()]), this.ExecuteClearAsync),
        new BuiltInSlashCommand(binder, "gold", CommandPermissions.Gold, Amount("amount", ArgumentReaders.WholeNumber), this.ExecuteGoldAsync),
        new BuiltInSlashCommand(binder, "diamond", CommandPermissions.Diamond, Amount("amount", ArgumentReaders.WholeNumber), this.ExecuteDiamondAsync),
        new BuiltInSlashCommand(binder, "repair", CommandPermissions.Repair, new CommandGrammar([CommandParameter.Self()]), this.ExecuteRepairAsync),
        new BuiltInSlashCommand(binder, "enchant", CommandPermissions.Enchant, new CommandGrammar(
            [
                CommandParameter.Self(),
                CommandParameter.Required("enchant", CommandArgumentKind.Enchantment),
                CommandParameter.Optional("rank", CommandArgumentKind.Number, ArgumentReaders.Rank("1..5")),
            ]), this.ExecuteEnchantAsync),
        new BuiltInSlashCommand(binder, "xp", CommandPermissions.Xp, Amount("amount", ArgumentReaders.Whole(1L, ">0")), this.ExecuteXpAsync),
        new BuiltInSlashCommand(binder, "level", CommandPermissions.Level, Amount("level", ArgumentReaders.Whole(1L, ">=1")), this.ExecuteLevelAsync),
    ];

    private static CommandGrammar Amount(string name, ArgumentReader reader) => new(
        [CommandParameter.Self(), CommandParameter.Required(name, CommandArgumentKind.Number, reader)]);

    private Task<CommandOutcome> ExecuteGiveAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        string item = arguments.Word("item")!;
        long count = arguments.ValueOr("count", 1L);
        return CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.GiveItem, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, StringArg0: item, IntArg0: count),
                ct: token).ConfigureAwait(false);

            if (res.Status == OpStatus.Invalid)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.ItemNotFound, item);
            }

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.ItemGiven, res.Arg0, res.Arg1, res.Arg2)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct);
    }

    private Task<CommandOutcome> ExecuteClearAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.ClearInventory, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                ct: token).ConfigureAwait(false);

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.InventoryCleared, res.Arg0, res.Arg1)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct);

    private Task<CommandOutcome> ExecuteGoldAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        this.ExecuteCurrencyAsync(invocation, arguments, WorldAdminActionKind.ModifyGold, CommandFeedbackTokens.Gold, ct);

    private Task<CommandOutcome> ExecuteDiamondAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        this.ExecuteCurrencyAsync(invocation, arguments, WorldAdminActionKind.ModifyDiamond, CommandFeedbackTokens.Diamond, ct);

    private Task<CommandOutcome> ExecuteCurrencyAsync(
        CommandInvocation invocation,
        CommandArguments arguments,
        WorldAdminActionKind actionKind,
        string currencyKey,
        CancellationToken ct)
    {
        long amount = arguments.ValueOr("amount", 0L);
        return CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(actionKind, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, IntArg0: amount),
                ct: token).ConfigureAwait(false);

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.CurrencyUpdated, res.Arg0, currencyKey, res.Arg1, res.Arg2)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct);
    }

    private Task<CommandOutcome> ExecuteRepairAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct) =>
        CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.RepairAll, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId),
                ct: token).ConfigureAwait(false);

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.EquipmentRepaired, res.Arg0, res.Arg1)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct);

    private Task<CommandOutcome> ExecuteEnchantAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        string enchant = arguments.Word("enchant")!;
        long rank = arguments.ValueOr("rank", 0L);
        return CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.EnchantHeldItem, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, StringArg0: enchant, IntArg0: rank),
                ct: token).ConfigureAwait(false);

            if (res.Status == OpStatus.Invalid)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.EnchantNotFound, enchant);
            }

            if (res.Status == OpStatus.Forbidden)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, enchant, CommandFeedbackTokens.Valid);
            }

            if (res.Status == OpStatus.Conflict)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.EmptyActiveSlot);
            }

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.ItemEnchanted, target.Name, res.Arg0, res.Arg1)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct);
    }

    private Task<CommandOutcome> ExecuteXpAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        long xp = arguments.ValueOr("amount", 0L);
        return CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.AddExperience, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, IntArg0: xp),
                ct: token).ConfigureAwait(false);

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.XpGranted, res.Arg1, res.Arg0, res.Arg2)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct);
    }

    private Task<CommandOutcome> ExecuteLevelAsync(CommandInvocation invocation, CommandArguments arguments, CancellationToken ct)
    {
        long level = arguments.ValueOr("level", 1L);
        return CommandTargetResolver.ForTargetsAsync(invocation.Caller, _roster, _world, arguments, async (target, token) =>
        {
            WorldAdminOutcome res = await _world.SubmitAdminActionAsync(
                new WorldAdminRequest(WorldAdminActionKind.SetLevel, invocation.Caller.ConnectionId, TargetConnectionId: target.ConnectionId, IntArg0: level),
                ct: token).ConfigureAwait(false);

            return res.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.LevelSet, res.Arg0, res.Arg1)
                : WorldFailureMapper.Map(res, target.Name);
        }, ct);
    }
}
