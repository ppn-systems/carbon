// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Social;

namespace Carbon.Application.Commands;

public static partial class BuiltInCommandCatalog
{
    private static async Task<CommandOutcome> ExecutePosAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (!ctx.TryResolveTargetPlayer(0, out ulong targetConn, out string targetName, out bool missingArg))
        {
            return missingArg
                ? CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/pos <player>")
                : CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, targetName);
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.QueryPosition, ctx.Caller.ConnectionId, TargetConnectionId: targetConn),
            ct: ct).ConfigureAwait(false);

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.Pos, res.Arg1, res.Arg2, res.Arg3, res.Arg0)
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteTpAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length == 0)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/tp [player] <x> <y> | /tp [player] <target>");
        }

        // /tp <targetPlayer> (self -> target)
        if (ctx.Args.Length == 1)
        {
            if (ctx.Caller.IsConsole)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/tp <player> <target>");
            }

            if (ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry dest))
            {
                AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
                    new AdminWorldRequest(AdminWorldActionKind.TeleportToPlayer, ctx.Caller.ConnectionId, TargetConnectionId: ctx.Caller.ConnectionId, IntArg0: (long)dest.ConnectionId),
                    ct: ct).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.Teleported, res.Arg0, res.Arg3, res.Arg1, res.Arg2)
                    : MapWorldFailure(res, dest.Name);
            }

            if (IsKnownWorldId(ctx.Services.World, ctx.Args[0]))
            {
                WorldTransferOutcome transfer = await ctx.Services.World.SubmitAdminWorldTransferAsync(ctx.Caller.ConnectionId, ctx.Args[0], ct: ct).ConfigureAwait(false);
                return transfer.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.ZoneTransferred, ctx.Caller.CharacterName, transfer.WorldId)
                    : CommandOutcome.Fail(CommandFeedbackCode.WorldNotFound, ctx.Args[0]);
            }

            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
        }

        // /tp <x> <y> OR /tp <player> <targetPlayer> OR /tp <player> <worldId>
        if (ctx.Args.Length == 2)
        {
            if (float.TryParse(ctx.Args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float selfX) &&
                float.TryParse(ctx.Args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float selfY))
            {
                if (ctx.Caller.IsConsole)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/tp <player> <x> <y>");
                }

                AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
                    new AdminWorldRequest(AdminWorldActionKind.TeleportToCoords, ctx.Caller.ConnectionId, TargetConnectionId: ctx.Caller.ConnectionId, FloatArg0: selfX, FloatArg1: selfY),
                    ct: ct).ConfigureAwait(false);

                return res.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.Teleported, res.Arg0, res.Arg3, res.Arg1, res.Arg2)
                    : MapWorldFailure(res, ctx.Caller.CharacterName);
            }

            if (!ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry mover))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
            }

            if (IsKnownWorldId(ctx.Services.World, ctx.Args[1]))
            {
                WorldTransferOutcome transfer = await ctx.Services.World.SubmitAdminWorldTransferAsync(mover.ConnectionId, ctx.Args[1], ct: ct).ConfigureAwait(false);
                return transfer.Status == OpStatus.Ok
                    ? CommandOutcome.Ok(CommandFeedbackCode.ZoneTransferred, mover.Name, transfer.WorldId)
                    : CommandOutcome.Fail(CommandFeedbackCode.WorldNotFound, ctx.Args[1]);
            }

            if (!ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[1], out OnlinePlayerEntry anchor))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[1]);
            }

            AdminWorldOutcome tpRes = await ctx.Services.World.SubmitAdminActionAsync(
                new AdminWorldRequest(AdminWorldActionKind.TeleportToPlayer, ctx.Caller.ConnectionId, TargetConnectionId: mover.ConnectionId, IntArg0: (long)anchor.ConnectionId),
                ct: ct).ConfigureAwait(false);

            return tpRes.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.Teleported, tpRes.Arg0, tpRes.Arg3, tpRes.Arg1, tpRes.Arg2)
                : MapWorldFailure(tpRes, mover.Name);
        }

        // /tp <player> <x> <y>
        if (!ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry targetPlayer))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
        }

        if (!float.TryParse(ctx.Args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ||
            !float.TryParse(ctx.Args[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float y))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/tp <player> <x> <y>");
        }

        AdminWorldOutcome moveRes = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.TeleportToCoords, ctx.Caller.ConnectionId, TargetConnectionId: targetPlayer.ConnectionId, FloatArg0: x, FloatArg1: y),
            ct: ct).ConfigureAwait(false);

        return moveRes.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.Teleported, moveRes.Arg0, moveRes.Arg3, moveRes.Arg1, moveRes.Arg2)
            : MapWorldFailure(moveRes, targetPlayer.Name);
    }

    private static async Task<CommandOutcome> ExecuteSpawnAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (!ctx.TryResolveTargetPlayer(0, out ulong targetConn, out string targetName, out bool missingArg))
        {
            return missingArg
                ? CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/spawn <player>")
                : CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, targetName);
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.TeleportToSpawn, ctx.Caller.ConnectionId, TargetConnectionId: targetConn),
            ct: ct).ConfigureAwait(false);

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.Spawned, res.Arg0, res.Arg3, res.Arg1, res.Arg2)
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteZoneAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/zone <worldId> [player]");
        }

        string worldId = ctx.Args[0].Trim();
        if (!IsKnownWorldId(ctx.Services.World, worldId))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.WorldNotFound, worldId);
        }

        if (!ctx.TryResolveTargetPlayer(1, out ulong targetConn, out string targetName, out bool missingArg))
        {
            return missingArg
                ? CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/zone <worldId> <player>")
                : CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, targetName);
        }

        WorldTransferOutcome outcome = await ctx.Services.World.SubmitAdminWorldTransferAsync(targetConn, worldId, ct: ct).ConfigureAwait(false);
        if (outcome.Status == OpStatus.Ok)
        {
            return CommandOutcome.Ok(CommandFeedbackCode.ZoneTransferred, targetName, outcome.WorldId);
        }

        if (outcome.Status == OpStatus.Invalid)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.NotAvailableInZone, worldId);
        }

        return CommandOutcome.Fail(CommandFeedbackCode.WorldNotFound, worldId);
    }

    private static async Task<CommandOutcome> ExecuteGiveAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length == 0)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/give [player] <item> [count]");
        }

        ulong targetConn;
        string targetName;
        string itemToken;
        long count = 1L;

        if (ctx.Args.Length == 1)
        {
            if (ctx.Caller.IsConsole)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/give <player> <item> [count]");
            }

            targetConn = ctx.Caller.ConnectionId;
            targetName = ctx.Caller.CharacterName;
            itemToken = ctx.Args[0];
        }
        else if (ctx.Args.Length == 2)
        {
            if (long.TryParse(ctx.Args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedCount))
            {
                if (ctx.Caller.IsConsole)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/give <player> <item> [count]");
                }

                if (parsedCount <= 0L)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, ctx.Args[1], "1..9999");
                }

                targetConn = ctx.Caller.ConnectionId;
                targetName = ctx.Caller.CharacterName;
                itemToken = ctx.Args[0];
                count = parsedCount;
            }
            else if (ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry explicitTarget))
            {
                targetConn = explicitTarget.ConnectionId;
                targetName = explicitTarget.Name;
                itemToken = ctx.Args[1];
            }
            else
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
            }
        }
        else
        {
            if (!ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry explicitTarget))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
            }

            if (!long.TryParse(ctx.Args[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count <= 0L)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, ctx.Args[2], "1..9999");
            }

            targetConn = explicitTarget.ConnectionId;
            targetName = explicitTarget.Name;
            itemToken = ctx.Args[1];
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.GiveItem, ctx.Caller.ConnectionId, TargetConnectionId: targetConn, StringArg0: itemToken, IntArg0: count),
            ct: ct).ConfigureAwait(false);

        if (res.Status == OpStatus.Invalid)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.ItemNotFound, itemToken);
        }

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.ItemGiven, res.Arg0, res.Arg1, res.Arg2)
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteClearAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (!ctx.TryResolveTargetPlayer(0, out ulong targetConn, out string targetName, out bool missingArg))
        {
            return missingArg
                ? CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/clear <player>")
                : CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, targetName);
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.ClearInventory, ctx.Caller.ConnectionId, TargetConnectionId: targetConn),
            ct: ct).ConfigureAwait(false);

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.InventoryCleared, res.Arg0, res.Arg1)
            : MapWorldFailure(res, targetName);
    }

    private static Task<CommandOutcome> ExecuteGoldAsync(CommandExecutionContext ctx, CancellationToken ct) =>
        ExecuteCurrencyAsync(ctx, AdminWorldActionKind.ModifyGold, "gold", "/gold [player] <amount>", ct);

    private static Task<CommandOutcome> ExecuteDiamondAsync(CommandExecutionContext ctx, CancellationToken ct) =>
        ExecuteCurrencyAsync(ctx, AdminWorldActionKind.ModifyDiamond, "diamond", "/diamond [player] <amount>", ct);

    private static async Task<CommandOutcome> ExecuteCurrencyAsync(
        CommandExecutionContext ctx,
        AdminWorldActionKind actionKind,
        string currencyKey,
        string syntax,
        CancellationToken ct)
    {
        if (ctx.Args.Length == 0 || ctx.Args.Length > 2)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, syntax);
        }

        ulong targetConn;
        string targetName;
        string rawAmount;
        if (ctx.Args.Length == 1)
        {
            if (ctx.Caller.IsConsole)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, syntax);
            }

            targetConn = ctx.Caller.ConnectionId;
            targetName = ctx.Caller.CharacterName;
            rawAmount = ctx.Args[0];
        }
        else
        {
            if (!ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry target))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
            }

            targetConn = target.ConnectionId;
            targetName = target.Name;
            rawAmount = ctx.Args[1];
        }

        if (!long.TryParse(rawAmount, NumberStyles.Integer, CultureInfo.InvariantCulture, out long amount))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, rawAmount, "integer");
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(actionKind, ctx.Caller.ConnectionId, TargetConnectionId: targetConn, IntArg0: amount),
            ct: ct).ConfigureAwait(false);

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.CurrencyUpdated, res.Arg0, currencyKey, res.Arg1, res.Arg2)
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteRepairAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (!ctx.TryResolveTargetPlayer(0, out ulong targetConn, out string targetName, out bool missingArg))
        {
            return missingArg
                ? CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/repair <player>")
                : CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, targetName);
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.RepairAll, ctx.Caller.ConnectionId, TargetConnectionId: targetConn),
            ct: ct).ConfigureAwait(false);

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.EquipmentRepaired, res.Arg0, res.Arg1)
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteEnchantAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length == 0)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/enchant [player] <enchant> [rank]");
        }

        ulong targetConn;
        string targetName;
        string enchantToken;
        long rank = 0L;

        if (ctx.Args.Length == 1)
        {
            if (ctx.Caller.IsConsole)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/enchant <player> <enchant> [rank]");
            }

            targetConn = ctx.Caller.ConnectionId;
            targetName = ctx.Caller.CharacterName;
            enchantToken = ctx.Args[0];
        }
        else if (ctx.Args.Length == 2)
        {
            if (long.TryParse(ctx.Args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedRank))
            {
                if (ctx.Caller.IsConsole)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/enchant <player> <enchant> [rank]");
                }

                targetConn = ctx.Caller.ConnectionId;
                targetName = ctx.Caller.CharacterName;
                enchantToken = ctx.Args[0];
                rank = parsedRank;
            }
            else if (ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry explicitTarget))
            {
                targetConn = explicitTarget.ConnectionId;
                targetName = explicitTarget.Name;
                enchantToken = ctx.Args[1];
            }
            else
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
            }
        }
        else
        {
            if (!ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry explicitTarget))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
            }

            if (!long.TryParse(ctx.Args[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out rank) || rank <= 0L)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, ctx.Args[2], "1..5");
            }

            targetConn = explicitTarget.ConnectionId;
            targetName = explicitTarget.Name;
            enchantToken = ctx.Args[1];
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.EnchantHeldItem, ctx.Caller.ConnectionId, TargetConnectionId: targetConn, StringArg0: enchantToken, IntArg0: rank),
            ct: ct).ConfigureAwait(false);

        if (res.Status == OpStatus.Invalid)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.EnchantNotFound, enchantToken);
        }

        if (res.Status == OpStatus.Conflict)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.EmptyActiveSlot);
        }

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.ItemEnchanted, targetName, res.Arg0, res.Arg1)
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteSummonAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/summon <monster> [count]");
        }

        long count = 1L;
        if (ctx.Args.Length >= 2 && (!long.TryParse(ctx.Args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count <= 0L))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, ctx.Args[1], "1..20");
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.SummonCreature, ctx.Caller.ConnectionId, StringArg0: ctx.Args[0], IntArg0: count),
            ct: ct).ConfigureAwait(false);

        if (res.Status == OpStatus.Invalid)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.MonsterNotFound, ctx.Args[0]);
        }

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.MonsterSummoned, res.Arg1, res.Arg0, "1")
            : MapWorldFailure(res, ctx.Args[0]);
    }

    private static async Task<CommandOutcome> ExecuteKillAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length >= 1 && string.Equals(ctx.Args[0], "monsters", StringComparison.OrdinalIgnoreCase))
        {
            AdminWorldOutcome mobRes = await ctx.Services.World.SubmitAdminActionAsync(
                new AdminWorldRequest(AdminWorldActionKind.KillTarget, ctx.Caller.ConnectionId, StringArg0: "monsters"),
                ct: ct).ConfigureAwait(false);
            return CommandOutcome.Ok(CommandFeedbackCode.MonstersCleared, mobRes.Arg0);
        }

        if (!ctx.TryResolveTargetPlayer(0, out ulong targetConn, out string targetName, out bool missingArg))
        {
            return missingArg
                ? CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/kill <player|monsters>")
                : CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, targetName);
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.KillTarget, ctx.Caller.ConnectionId, TargetConnectionId: targetConn),
            ct: ct).ConfigureAwait(false);

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.PlayerKilled, res.Arg0)
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteHealAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (!ctx.TryResolveTargetPlayer(0, out ulong targetConn, out string targetName, out bool missingArg))
        {
            return missingArg
                ? CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/heal <player>")
                : CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, targetName);
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.HealPlayer, ctx.Caller.ConnectionId, TargetConnectionId: targetConn),
            ct: ct).ConfigureAwait(false);

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.Healed, res.Arg0)
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteFeedAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (!ctx.TryResolveTargetPlayer(0, out ulong targetConn, out string targetName, out bool missingArg))
        {
            return missingArg
                ? CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/feed <player>")
                : CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, targetName);
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.FeedPlayer, ctx.Caller.ConnectionId, TargetConnectionId: targetConn),
            ct: ct).ConfigureAwait(false);

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.Fed, res.Arg0)
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteEffectAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length == 0)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/effect [player] <clear|effect> [seconds] [level]");
        }

        int argOffset = 0;
        ulong targetConn = ctx.Caller.ConnectionId;
        string targetName = ctx.Caller.CharacterName;

        if (!string.Equals(ctx.Args[0], "clear", StringComparison.OrdinalIgnoreCase) &&
            ctx.Args.Length >= 2 &&
            ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry explicitTarget))
        {
            targetConn = explicitTarget.ConnectionId;
            targetName = explicitTarget.Name;
            argOffset = 1;
        }
        else if (ctx.Caller.IsConsole && !(string.Equals(ctx.Args[0], "clear", StringComparison.OrdinalIgnoreCase) && ctx.Args.Length >= 2))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/effect <player> <clear|effect> [seconds] [level]");
        }

        if (string.Equals(ctx.Args[argOffset], "clear", StringComparison.OrdinalIgnoreCase))
        {
            if (argOffset == 0 && ctx.Args.Length >= 2)
            {
                if (!ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[1], out OnlinePlayerEntry clearTarget))
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[1]);
                }

                targetConn = clearTarget.ConnectionId;
                targetName = clearTarget.Name;
            }
            else if (targetConn == 0UL)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/effect <player> clear");
            }

            AdminWorldOutcome clearRes = await ctx.Services.World.SubmitAdminActionAsync(
                new AdminWorldRequest(AdminWorldActionKind.ClearStatusEffects, ctx.Caller.ConnectionId, TargetConnectionId: targetConn),
                ct: ct).ConfigureAwait(false);

            return clearRes.Status == OpStatus.Ok
                ? CommandOutcome.Ok(CommandFeedbackCode.EffectCleared, clearRes.Arg0, "all")
                : MapWorldFailure(clearRes, targetName);
        }

        string effectKey = ctx.Args[argOffset];
        float duration = 30f;
        long level = 1L;
        if (ctx.Args.Length > argOffset + 1 && (!float.TryParse(ctx.Args[argOffset + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out duration) || duration <= 0f))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, ctx.Args[argOffset + 1], ">0");
        }

        if (ctx.Args.Length > argOffset + 2 && (!long.TryParse(ctx.Args[argOffset + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out level) || level <= 0L))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, ctx.Args[argOffset + 2], "1..10");
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.ApplyStatusEffect, ctx.Caller.ConnectionId, TargetConnectionId: targetConn, StringArg0: effectKey, FloatArg0: duration, IntArg0: level),
            ct: ct).ConfigureAwait(false);

        if (res.Status == OpStatus.Invalid)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.EffectNotFound, effectKey);
        }

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.EffectApplied, res.Arg0, res.Arg1, res.Arg2, level.ToString(CultureInfo.InvariantCulture))
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteXpAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length == 0 || ctx.Args.Length > 2)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/xp [player] <amount>");
        }

        ulong targetConn;
        string targetName;
        string rawAmount;
        if (ctx.Args.Length == 1)
        {
            if (ctx.Caller.IsConsole)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/xp <player> <amount>");
            }

            targetConn = ctx.Caller.ConnectionId;
            targetName = ctx.Caller.CharacterName;
            rawAmount = ctx.Args[0];
        }
        else
        {
            if (!ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry explicitTarget))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
            }

            targetConn = explicitTarget.ConnectionId;
            targetName = explicitTarget.Name;
            rawAmount = ctx.Args[1];
        }

        if (!long.TryParse(rawAmount, NumberStyles.Integer, CultureInfo.InvariantCulture, out long xp) || xp <= 0L)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, rawAmount, ">0");
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.AddExperience, ctx.Caller.ConnectionId, TargetConnectionId: targetConn, IntArg0: xp),
            ct: ct).ConfigureAwait(false);

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.XpGranted, res.Arg1, res.Arg0, res.Arg2)
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteLevelAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length == 0 || ctx.Args.Length > 2)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/level [player] <level>");
        }

        ulong targetConn;
        string targetName;
        string rawLevel;
        if (ctx.Args.Length == 1)
        {
            if (ctx.Caller.IsConsole)
            {
                return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/level <player> <level>");
            }

            targetConn = ctx.Caller.ConnectionId;
            targetName = ctx.Caller.CharacterName;
            rawLevel = ctx.Args[0];
        }
        else
        {
            if (!ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry explicitTarget))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
            }

            targetConn = explicitTarget.ConnectionId;
            targetName = explicitTarget.Name;
            rawLevel = ctx.Args[1];
        }

        if (!long.TryParse(rawLevel, NumberStyles.Integer, CultureInfo.InvariantCulture, out long level) || level < 1L)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, rawLevel, ">=1");
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.SetLevel, ctx.Caller.ConnectionId, TargetConnectionId: targetConn, IntArg0: level),
            ct: ct).ConfigureAwait(false);

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.LevelSet, res.Arg0, res.Arg1)
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteGodAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        ulong targetConn = ctx.Caller.ConnectionId;
        string targetName = ctx.Caller.CharacterName;
        long mode = -1L;
        bool desired = true;

        if (ctx.Args.Length == 1)
        {
            if (TryParseToggle(ctx.Args[0], out bool parsedToggle))
            {
                if (ctx.Caller.IsConsole)
                {
                    return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/god <player> [on|off]");
                }

                mode = 1L;
                desired = parsedToggle;
            }
            else if (ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry explicitTarget))
            {
                targetConn = explicitTarget.ConnectionId;
                targetName = explicitTarget.Name;
            }
            else
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
            }
        }
        else if (ctx.Args.Length >= 2)
        {
            if (!ctx.Services.Roster.TryFindOnlinePlayer(ctx.Args[0], out OnlinePlayerEntry explicitTarget))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
            }

            if (!TryParseToggle(ctx.Args[1], out desired))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, ctx.Args[1], "on|off");
            }

            targetConn = explicitTarget.ConnectionId;
            targetName = explicitTarget.Name;
            mode = 1L;
        }
        else if (ctx.Caller.IsConsole)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, "/god <player> [on|off]");
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.ToggleGodMode, ctx.Caller.ConnectionId, TargetConnectionId: targetConn, IntArg0: mode, BoolArg: desired),
            ct: ct).ConfigureAwait(false);

        return res.Status == OpStatus.Ok
            ? CommandOutcome.Ok(CommandFeedbackCode.GodModeToggled, res.Arg0, res.Flag ? "on" : "off")
            : MapWorldFailure(res, targetName);
    }

    private static async Task<CommandOutcome> ExecuteTimeAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length == 0 || string.Equals(ctx.Args[0], "query", StringComparison.OrdinalIgnoreCase))
        {
            AdminWorldOutcome queryRes = await ctx.Services.World.SubmitAdminActionAsync(
                new AdminWorldRequest(AdminWorldActionKind.QueryTime, ctx.Caller.ConnectionId),
                ct: ct).ConfigureAwait(false);
            string hhMm = FormatHourClock(queryRes.Arg0);
            return CommandOutcome.Ok(CommandFeedbackCode.TimeQuery, hhMm, queryRes.Arg0, queryRes.Flag ? "frozen" : "running");
        }

        string sub = ctx.Args[0].ToLowerInvariant();
        if (sub == "set")
        {
            if (!ctx.Services.Authorization.CanExecute(ctx.Caller, "command.time.set"))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, "time set");
            }

            if (ctx.Args.Length < 2 || !TryParseHour(ctx.Args[1], out float targetHour))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/time set <day|noon|sunset|night|midnight|0..24>");
            }

            AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
                new AdminWorldRequest(AdminWorldActionKind.SetTime, ctx.Caller.ConnectionId, FloatArg0: targetHour),
                ct: ct).ConfigureAwait(false);

            return CommandOutcome.Ok(CommandFeedbackCode.TimeSet, FormatHourClock(res.Arg0));
        }

        if (sub == "add")
        {
            if (!ctx.Services.Authorization.CanExecute(ctx.Caller, "command.time.add"))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, "time add");
            }

            if (ctx.Args.Length < 2 || !long.TryParse(ctx.Args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/time add <ticks>");
            }

            AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
                new AdminWorldRequest(AdminWorldActionKind.AddTime, ctx.Caller.ConnectionId, IntArg0: ticks),
                ct: ct).ConfigureAwait(false);

            return CommandOutcome.Ok(CommandFeedbackCode.TimeSet, FormatHourClock(res.Arg0));
        }

        if (sub == "freeze")
        {
            if (!ctx.Services.Authorization.CanExecute(ctx.Caller, "command.time.freeze"))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.PermissionDenied, "time freeze");
            }

            bool freeze = true;
            if (ctx.Args.Length >= 2 && !TryParseToggle(ctx.Args[1], out freeze))
            {
                return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, ctx.Args[1], "on|off");
            }

            AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
                new AdminWorldRequest(AdminWorldActionKind.FreezeTime, ctx.Caller.ConnectionId, BoolArg: freeze),
                ct: ct).ConfigureAwait(false);

            return CommandOutcome.Ok(CommandFeedbackCode.TimeFrozen, res.Flag ? "on" : "off");
        }

        return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/time <query|set|add|freeze> [value]");
    }

    private static async Task<CommandOutcome> ExecuteWeatherAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/weather <clear|rain|thunder>");
        }

        if (!TryParseWeather(ctx.Args[0], out WeatherKind weather))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, ctx.Args[0], "clear|rain|thunder");
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.SetWeather, ctx.Caller.ConnectionId, Weather: weather),
            ct: ct).ConfigureAwait(false);

        return CommandOutcome.Ok(CommandFeedbackCode.WeatherSet, res.Arg0, "0");
    }

    private static bool IsKnownWorldId(IAuthoritativeWorld world, string worldId)
    {
        IReadOnlyList<string> ids = world.WorldIds;
        for (int i = 0; i < ids.Count; i++)
        {
            if (string.Equals(ids[i], worldId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryParseToggle(string raw, out bool value)
    {
        if (string.Equals(raw, "on", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(raw, "1", StringComparison.Ordinal))
        {
            value = true;
            return true;
        }

        if (string.Equals(raw, "off", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(raw, "0", StringComparison.Ordinal))
        {
            value = false;
            return true;
        }

        value = false;
        return false;
    }

    private static bool TryParseHour(string raw, out float hour)
    {
        switch (raw.Trim().ToLowerInvariant())
        {
            case "day":
            case "morning":
                hour = 6f;
                return true;
            case "noon":
                hour = 12f;
                return true;
            case "sunset":
            case "dusk":
                hour = 18f;
                return true;
            case "night":
                hour = 20f;
                return true;
            case "midnight":
                hour = 0f;
                return true;
            default:
                if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out hour) && float.IsFinite(hour))
                {
                    return true;
                }

                hour = 0f;
                return false;
        }
    }

    private static bool TryParseWeather(string raw, out WeatherKind weather)
    {
        switch (raw.Trim().ToLowerInvariant())
        {
            case "clear":
                weather = WeatherKind.Clear;
                return true;
            case "rain":
                weather = WeatherKind.Rain;
                return true;
            case "thunder":
            case "storm":
                weather = WeatherKind.Thunder;
                return true;
            default:
                weather = WeatherKind.Clear;
                return false;
        }
    }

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
}
